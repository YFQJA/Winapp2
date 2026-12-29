'    Copyright (C) 2018-2026 Hazel Ward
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
''' <summary> Holds functions used for checking for and updating winapp2.ini and winapp2ool.exe </summary>
Public Module updater

    ''' <summary> The latest available verson of winapp2ool from GitHub </summary>
    Public Property latestVersion As String = ""
    ''' <summary> The latest available version of winapp2.ini from GitHub </summary>
    Public Property latestWa2Ver As String = ""
    ''' <summary> The local version of winapp2.ini (if available) </summary>
    Public Property localWa2Ver As String = "000000"
    ''' <summary> Indicates that a winapp2ool update is available from GitHub </summary>
    Public Property updateIsAvail As Boolean = False
    ''' <summary> Indicates that a winapp2.ini update is available from GitHub </summary>
    Public Property waUpdateIsAvail As Boolean = False
    ''' <summary> The local version of winapp2ool </summary>
    Public Property currentVersion As String = ""
    ''' <summary> Indicates that an update check has been performed </summary>
    Public Property checkedForUpdates As Boolean = False

    ''' <summary>Compare parsed version components without rewriting the version strings.</summary>
    Friend Function IsNewerToolVersion(local As String, remote As String) As Boolean
        Dim installed As Version = Nothing, available As Version = Nothing
        Return Version.TryParse(local, installed) AndAlso Version.TryParse(remote, available) AndAlso
               available.CompareTo(installed) > 0
    End Function

    Public Function getRemoteVersion(remotelink As String) As String
        If remotelink Is Nothing Then argIsNull(NameOf(remotelink)) : Return ""
        Dim tmpPath = setDownloadedFileStage(remotelink)
        If tmpPath Is Nothing Then Return ""
        Try
            Return getVersionFromLocalFile(tmpPath)
        Finally
            File.Delete(tmpPath)
        End Try
    End Function

    ''' <summary> Checks the versions of winapp2ool, .NET, and winapp2.ini and notes which, if any, are out of date </summary>
    ''' <param name="cond"> Indicates that the update check should be performed <br /> Optional, Default: <c> False </c> </param>
    Public Sub checkUpdates(Optional cond As Boolean = False)
        If checkedForUpdates Or Not cond Then Return
        gLog("Checking for updates")
        ' Query the latest winapp2ool.exe and winapp2.ini versions 
        toolVersionCheck()
        ' If winapp2.ini doesn't exist, an update is necessarily available. Avoid downloading in this case 
        ' anti virus vendors don't seem to like the fact that winapp2ool downloads a configuration file, particularly one containing 
        ' commands pertaining to yet more anti virus. If we can avoid doing this by default, we may be able to more easily fly under the radar 
        latestWa2Ver = getRemoteVersion(getWinappLink)
        ' This should only be true if a user somehow has internet but cannot otherwise connect to the GitHub resources used to check for updates
        ' In this instance we should consider the update check to have failed and put the application into offline mode
        If String.IsNullOrWhiteSpace(latestVersion) OrElse String.IsNullOrWhiteSpace(latestWa2Ver) Then
            updateCheckFailed("online", True)
            Return
        End If

        updateIsAvail = IsNewerToolVersion(currentVersion, latestVersion)
        localWa2Ver = getVersionFromLocalFile()
        waUpdateIsAvail = Val(latestWa2Ver) > Val(localWa2Ver)
        checkedForUpdates = True
        gLog("Update check complete:")
        gLog($"Winapp2ool:")
        gLog("  Local: " & currentVersion)
        gLog("  Remote: " & latestVersion)
        gLog($"{getLocalWinappName()}:")
        gLog("  Local: " & localWa2Ver)
        gLog("  Remote: " & latestWa2Ver)
        Dim bothUpdatesAreAvail = waUpdateIsAvail And updateIsAvail
        Dim updHeader = $"Update{If(bothUpdatesAreAvail, "s", "")} available for {If(updateIsAvail, "winapp2ool ", "")}{If(bothUpdatesAreAvail, "and ", "")}{If(waUpdateIsAvail, getLocalWinappName(), "")}"
        setNextMenuHeaderText(updHeader, waUpdateIsAvail Or updateIsAvail, ConsoleColor.Green)

    End Sub

    '''<summary> Performs the version checking for winapp2ool.exe </summary>
    Private Sub toolVersionCheck()
        ' Let's just assume winapp2ool didn't update after we've checked for updates
        If Not latestVersion.Length = 0 Then Return
        If Not isBeta Then
            ' We use the txt file method for release builds to maintain support for update notifications on platforms that can't download executables
            latestVersion = getRemoteVersion(toolVerLink)
        Else
            If cantDownloadExecutable Then latestVersion = "000000 (update check disabled)" : Return
            If Not alreadyDownloadedExecutable Then
                Try
                    Dim tmpPath = setDownloadedFileStage(betaToolLink)
                    If tmpPath Is Nothing Then Return
                    Try
                        latestVersion = FileVersionInfo.GetVersionInfo(tmpPath).FileVersion
                        alreadyDownloadedExecutable = True
                    Finally
                        File.Delete(tmpPath)
                    End Try
                Catch ex As FileNotFoundException
                    handleFileNotFoundException(ex)
                End Try
            End If
        End If
    End Sub

    ''' <summary> Handles the case where the update check has failed </summary>
    ''' <param name="name"> The name of the component whose update check failed </param>
    ''' <param name="chkOnline"> A flag specifying that the internet connection should be retested </param>
    Private Sub updateCheckFailed(name As String, Optional chkOnline As Boolean = False)
        setNextMenuHeaderText($"/!\ {name} update check failed. /!\", printColor:=ConsoleColor.Red)
        localWa2Ver = "000000"
        If chkOnline Then chkOfflineMode()
    End Sub

    ''' <summary> Attempts to return the version number from a file found on disk, returns <c> "000000" </c> if it's unable to do so </summary>
    ''' <param name="path"> The path of the file whose version number will be queried </param>
    Private Function getVersionFromLocalFile(Optional path As String = "") As String
        ' Handle a special version.txt edge case
        If path.EndsWith("version.txt", StringComparison.InvariantCultureIgnoreCase) Then Return getFileDataAtLineNum(path)
        If path.Length = 0 Then path = IO.Path.Combine(Environment.CurrentDirectory, getLocalWinappName())
        If Not File.Exists(path) Then Return "000000 (file not found)"
        Dim versionString = getFileDataAtLineNum(path)
        Return If(versionString.ToUpperInvariant.Contains("VERSION"), versionString.Split(CChar(" "))(2), "000000 (version not found)")
    End Function

    ''' <summary> Updates the offline status of winapp2ool </summary>
    Public Sub chkOfflineMode()
        gLog("Checking online status")
        isOffline = Not checkOnline()
    End Sub

    ''' <summary> Replaces the currently running executable with the latest from GitHub before launching that new executable and closing the current one,
    ''' ensures that this change can be undone by backing up the current version before replacing it </summary>
    Public Sub autoUpdate(Optional resumeArgs As String() = Nothing)
        If isOffline Then
            If IsCommandLineMode OrElse SuppressOutput Then Environment.ExitCode = 1
            setNextMenuHeaderText("Offline mode. The existing tool was kept.", printColor:=ConsoleColor.Red)
            Return
        End If
        gLog("Starting auto update process")
        ' The only time currentVersion will still be blank when we arrive at this line is if winapp2ool is launched with the -autoupdate flag 
        Dim running = Reflection.Assembly.GetEntryAssembly().Location
        Dim staged = setDownloadedFileStage(toolExeLink(), Path.GetDirectoryName(running))
        If staged Is Nothing Then
            setNextMenuHeaderText("Download failed. The existing tool was kept.", printColor:=ConsoleColor.Red)
            If IsCommandLineMode OrElse SuppressOutput Then Environment.ExitCode = 1
            Return
        End If

        Dim child As Process = Nothing
        Try
            InstallStagedTool(staged, running,
                Sub(executable)
                    ' Explicit silent updates end here. Only -autoupdate supplies a module to resume.
                    If resumeArgs Is Nothing AndAlso SuppressOutput Then Return
                    child = Process.Start(executable, UpdateArguments(resumeArgs))
                    If child Is Nothing Then Throw New IOException("Unable to start the update.")
                End Sub)
        Finally
            If File.Exists(staged) Then File.Delete(staged)
        End Try
        If child IsNot Nothing AndAlso SuppressOutput Then
            child.WaitForExit()
            Environment.ExitCode = child.ExitCode
            child.Dispose()
        End If
        Environment.Exit(Environment.ExitCode)
    End Sub

    Friend Function UpdateArguments(resumeArgs As String()) As String
        If resumeArgs Is Nothing OrElse Not resumeArgs.Any(Function(a) a.Equals("-autoupdate", StringComparison.OrdinalIgnoreCase)) Then Return ""
        Return String.Join(" ", resumeArgs.Where(Function(a) Not a.Equals("-autoupdate", StringComparison.OrdinalIgnoreCase)).
                           Select(AddressOf QuoteArgument))
    End Function

    ' .NET Framework Process.Start takes a Windows command line, not an argv array.
    ' Escape backslashes preceding a quote or the closing delimiter.
    Private Function QuoteArgument(value As String) As String
        Dim result As New Text.StringBuilder("""")
        Dim slashes = 0
        For Each c In value
            If c = "\"c Then
                slashes += 1
            Else
                result.Append("\"c, If(c = """"c, slashes * 2 + 1, slashes)).Append(c)
                slashes = 0
            End If
        Next
        Return result.Append("\"c, slashes * 2).Append(""""c).ToString()
    End Function

    Friend Sub InstallStagedTool(staged As String, running As String, launch As Action(Of String))
        Dim backup = running & "." & Guid.NewGuid().ToString("N") & ".bak"
        Dim candidateId = AtomicFile.Identity(staged)
        Dim candidateBytes = File.ReadAllBytes(staged)
        File.Replace(staged, running, backup)
        Try
            launch(running)
        Catch
            ' The old image may still be executing from the backup and cannot be moved.
            ' Copy it through a fresh sibling, leaving the backup available for recovery.
            AtomicFile.Write(running,
                Sub(output)
                    Using previous = File.OpenRead(backup)
                        previous.CopyTo(output)
                    End Using
                End Sub,
                Sub(restored)
                    If Not Object.Equals(candidateId, AtomicFile.Identity(running)) OrElse
                       Not File.ReadAllBytes(running).SequenceEqual(candidateBytes) Then
                        Throw New IOException($"Update target changed during launch. Previous tool kept at {backup}")
                    End If
                End Sub)
            Throw
        End Try
    End Sub

    '''<summary> Deletes a file from the disk if it exists </summary>
    Public Sub fDelete(path As String)
        Try
            If File.Exists(path) Then File.Delete(path)
        Catch ex As IOException
            gLog("Failed to delete file")
            handleIOException(ex)
        End Try
    End Sub
End Module