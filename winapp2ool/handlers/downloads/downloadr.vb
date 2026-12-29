'    Copyright (C) 2018-2025 Hazel Ward
' 
'    This file is a part of Winapp2ool
' 
'    Winapp2ool is free software: you can redistribute it and/or modify
'    it under the terms of the GNU General Public License as published by
'    the Free Software Foundation, either version 3 of the License, or
'    (at your option) any later version.
'
'    Winapp2ool is distributed in the hope that it will be useful,
'    but WITHOUT ANY WARRANTY; without even the implied warranty of
'    MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE.  See the
'    GNU General Public License for more details.
'
'    You should have received a copy of the GNU General Public License
'    along with Winapp2ool.  If not, see <http://www.gnu.org/licenses/>.

Option Strict On

Imports System.IO
Imports System.Net

''' <summary> 
''' Downloadr is a winapp2ool module which provides the ability to download files from the 
''' internet to the rest of the application
''' </summary>
Module downloadr

    ''' <summary> 
    ''' Attempts to download a file from the internet, returns a boolean indicating the success of the download 
    ''' </summary>
    ''' 
    ''' <param name="link">
    ''' A URL pointing to a file to be downloaded 
    ''' </param>
    ''' 
    ''' <param name="path">
    ''' The path on disk to which the downloaded file should be saved 
    ''' </param>
    ''' 
    ''' <returns> <c> True </c> if the download is successful, <br />
    ''' <c> False </c> otherwise 
    ''' </returns>
    Public Function dlFile(link As String,
                           path As String) As Boolean

        Try

            Dim source As New Uri(link)
            If isOffline AndAlso Not source.IsFile Then Return False
            AtomicFile.Write(path,
                Sub(output)
                    Using client As New WebClient(), input = client.OpenRead(source)
                        input.CopyTo(output)
                        CheckTransfer(output.Length, client.ResponseHeaders("Content-Length"),
                                      client.ResponseHeaders("Transfer-Encoding"))
                    End Using
                End Sub,
                Sub(staged) ValidateDownload(source, staged), preservePrevious:=True)
            Return True

        Catch ex As WebException

            handleWebException(ex)
            Return False

        Catch e As Exception

            gLog($"Download to {path} failed: {e.Message}")
            Return False

        End Try

    End Function

    Friend Sub CheckTransfer(received As Long, contentLength As String, transferEncoding As String)
        Dim expected As Long
        ' WebClient verifies the terminating chunk of a chunked response. A bare EOF
        ' without either framing mechanism cannot distinguish truncation from success.
        Dim complete = If(String.IsNullOrEmpty(contentLength),
                          String.Equals(transferEncoding, "chunked", StringComparison.OrdinalIgnoreCase),
                          Long.TryParse(contentLength, expected) AndAlso received = expected)
        If received <= 0 OrElse Not complete Then Throw New InvalidDataException("Empty or incomplete download.")
    End Sub

    ' All seven published flavors include directory-only paths ending in a backslash.
    Friend Function IsCompleteFileKey(parts As String()) As Boolean
        If parts.Length > 3 OrElse parts.Any(Function(p) String.IsNullOrWhiteSpace(p)) Then Return False
        If parts.Length = 1 Then Return parts(0).EndsWith("\", StringComparison.Ordinal)
        Return parts.Length = 2 OrElse {"RECURSE", "REMOVESELF"}.Contains(parts(2).ToUpperInvariant())
    End Function

    Friend Sub ValidateDownload(source As Uri, staged As String)
        Select Case Path.GetExtension(source.AbsolutePath).ToLowerInvariant()
            Case ".ini", ".rules"
                Dim rules = iniFile2.FromFile(staged)
                If rules.Count = 0 OrElse rules.Any(Function(section) section.Keys.Count = 0) Then
                    Throw New InvalidDataException("Missing or incomplete rule sections.")
                End If

                ' Winapp2 publishes both the version and section count. A partial response
                ' with a valid first section must not replace the last good rules.
                If Path.GetFileNameWithoutExtension(source.AbsolutePath).Equals("winapp2", StringComparison.OrdinalIgnoreCase) Then
                    ' Every published flavor is newline-terminated. Counting sections alone
                    ' misses a transfer that ends inside the last section or pattern.
                    Using input = File.OpenRead(staged)
                        input.Seek(-1, SeekOrigin.End)
                        If input.ReadByte() <> 10 Then Throw New InvalidDataException("Incomplete final Winapp2 line.")
                    End Using
                    For Each section In rules
                        If Not section.Keys.Any(Function(key) key.typeIs("FileKey") OrElse key.typeIs("RegKey")) OrElse
                           section.Keys.Any(Function(key) String.IsNullOrEmpty(key.Value) OrElse key.KeyType = "Error") Then
                            Throw New InvalidDataException($"Incomplete Winapp2 section: {section.Name}")
                        End If
                        For Each key In section.Keys.Where(Function(k) k.typeIs("FileKey"))
                            If Not IsCompleteFileKey(key.PipeSplit) Then
                                Throw New InvalidDataException($"Incomplete FileKey in {section.Name}")
                            End If
                        Next
                    Next
                    Dim header = File.ReadLines(staged).Take(2).ToArray()
                    Dim count As Integer
                    Const prefix As String = "; # of entries: "
                    If header.Length <> 2 OrElse Not Text.RegularExpressions.Regex.IsMatch(header(0), "^; Version: [0-9]{6}$") OrElse
                       Not header(1).StartsWith(prefix, StringComparison.Ordinal) OrElse
                       Not Integer.TryParse(header(1).Substring(prefix.Length).Replace(",", ""), count) OrElse count <> rules.Count Then
                        Throw New InvalidDataException("Incomplete Winapp2 release or invalid header.")
                    End If
                End If
            Case ".exe"
                If Not Reflection.AssemblyName.GetAssemblyName(staged).Name.Equals("winapp2ool", StringComparison.OrdinalIgnoreCase) Then
                    Throw New InvalidDataException("Unexpected executable.")
                End If
        End Select
    End Sub

    ''' <summary>
    ''' Downloads a file from the internet to the path described by an <c>iniFileChooser</c>,
    ''' optionally prompting the user to rename the download or overwrite existing files
    ''' </summary>
    '''
    ''' <param name="pathHolder">
    ''' The <c>iniFileChooser</c> describing the save location
    ''' </param>
    '''
    ''' <param name="link">
    ''' A URL pointing to a file to be downloaded
    ''' </param>
    '''
    ''' <param name="prompt">
    ''' Indicates that a "rename file" prompt should be shown if the target path already exists
    ''' <br /> Optional, Default: <c> True </c>
    ''' </param>
    '''
    ''' <param name="quietly">
    ''' Indicates that all downloading output should be suppressed
    ''' <br /> Optional, Default: <c> False </c>
    ''' </param>
    Public Function download(pathHolder As iniFileChooser,
                             link As String,
                    Optional prompt As Boolean = True,
                    Optional quietly As Boolean = False) As Boolean

        If Not Directory.Exists(pathHolder.Dir) Then Directory.CreateDirectory(pathHolder.Dir)

        If prompt AndAlso File.Exists(pathHolder.Path()) AndAlso Not SuppressOutput AndAlso Not quietly Then
            cwl($"{pathHolder.Name} already exists in the target directory.")
            Console.Write("Enter a new file name, or leave blank to overwrite the existing file: ")
            Dim nfilename = Console.ReadLine()
            If Not nfilename.Trim.Length = 0 Then pathHolder.Name = nfilename
        End If

        cwl($"Downloading {pathHolder.Name}...", Not quietly)

        Dim success = dlFile(link, pathHolder.Path())

        cwl($"Download {If(success, "Complete.", "Failed.")}", Not quietly)
        cwl($"{If(success, "Downloaded", "Unable to download")} {pathHolder.Name} to {pathHolder.Dir}", Not quietly)

        setNextMenuHeaderText($"Download {If(success, "", "in")}complete: {pathHolder.Name}", Not success AndAlso Not quietly, ConsoleColor.Red)

        If Not success Then
            If IsCommandLineMode Then Environment.ExitCode = 1
            If Not quietly AndAlso Not SuppressOutput Then crl()
        End If
        Return success

    End Function

    ''' <summary>
    ''' Reads a file until a specified line number, returns the contents of that line
    ''' </summary>
    ''' 
    ''' <param name="lineNum"> 
    ''' The line number to return from the file 
    ''' </param>
    ''' 
    Public Function getFileDataAtLineNum(path As String,
                                Optional lineNum As Integer = 1) As String

        Dim out As String = ""

        Try

            Dim reader = New StreamReader(path)
            out = getTargetLine(reader, lineNum)
            reader.Close()

            If out Is Nothing Then Throw New ArgumentException(paramName:=NameOf(lineNum), message:=$"{lineNum} didn't return any data. It may be greater than the number of lines in the file.")

        Catch ex As ArgumentException

            handleInvalidArgException(ex, False, True)
            Return ""

        End Try

        Return out

    End Function

    ''' <summary> 
    ''' Attempts to connect to the internet 
    ''' </summary>
    ''' 
    ''' <returns> 
    ''' <c> True </c> If the connection is successful, <br />
    ''' <c> False </c> otherwise
    ''' </returns>
    Public Function checkOnline() As Boolean

        If isOffline Then Return False

        Try

            Dim wc As New WebClient

            gLog("Attempting to connect to GitHub")
            wc.OpenRead("http://www.github.com").Close()
            gLog("Established connection to GitHub")
            wc.Dispose()

            Return True

        Catch ex As WebException

            handleWebException(ex)
            Return False

        End Try

    End Function

    ''' <summary> 
    ''' Reads a file only until reaching a specific line and then returns that line as a String 
    ''' </summary>
    ''' 
    ''' <param name="reader">
    ''' An open file stream 
    ''' </param>
    ''' 
    ''' <param name="lineNum">
    ''' The target line number 
    ''' </param>
    ''' 
    ''' <returns> 
    ''' The String on the line given by <paramref name="lineNum"/> 
    ''' </returns>
    Private Function getTargetLine(reader As StreamReader,
                                   lineNum As Integer) As String

        Dim out = ""
        Dim curLine = 1

        While curLine <= lineNum

            out = reader.ReadLine()
            curLine += 1

        End While

        Return out

    End Function

    ''' <summary> 
    ''' Downloads a file to the Windows temporary directory and returns its path. 
    ''' If the file already exists, it will be deleted and overwritten with the downloaded file 
    ''' </summary>
    ''' 
    ''' <param name="remotelink">
    ''' A URL pointing to a file to be downloaded 
    ''' </param>
    Public Function setDownloadedFileStage(remotelink As String, Optional directoryPath As String = Nothing) As String

        Dim name = Path.GetFileName(New Uri(remotelink).AbsolutePath)
        Dim tmpPath = Path.Combine(If(directoryPath, Path.GetTempPath()), Guid.NewGuid().ToString("N") & "-" & name)
        If Not dlFile(remotelink, tmpPath) Then Return Nothing
        Return tmpPath

    End Function

    ''' <summary>
    ''' Attempts to create an <c>iniFile2</c> using the data provided by <paramref name="address"/>
    ''' </summary>
    '''
    ''' <param name="address">
    ''' A URL pointing to a .ini file to be downloaded
    ''' </param>
    '''
    ''' <returns>
    ''' An <c>iniFile2</c> created using the remote data if that data is properly formatted, <br/>
    ''' <c>Nothing</c> otherwise
    ''' </returns>
    Public Function getRemoteIniFile2(address As String) As iniFile2

        Dim path = setDownloadedFileStage(address)
        If path Is Nothing Then Return Nothing
        Try
            Return iniFile2.FromFile(path)
        Finally
            File.Delete(path)
        End Try

    End Function

End Module
