Option Strict On
Imports System.IO
Imports System.Runtime.InteropServices
Imports Microsoft.Win32.SafeHandles

' Publish only after writing, closing and validating a private file on the same volume.
Friend Module AtomicFile

    ' Compare volume and file index instead of spellings. This also covers junctions,
    ' short names and hard links without rejecting a separate output through a junction.
    <StructLayout(LayoutKind.Sequential)>
    Private Structure FileInformation
        Public Attributes As UInteger
        Public Created, Accessed, Written As ComTypes.FILETIME
        Public Volume, SizeHigh, SizeLow, Links, IndexHigh, IndexLow As UInteger
    End Structure

    <DllImport("kernel32.dll", CharSet:=CharSet.Unicode, SetLastError:=True)>
    Private Function CreateFile(name As String, access As UInteger, share As FileShare,
                                security As IntPtr, disposition As FileMode, flags As UInteger,
                                template As IntPtr) As SafeFileHandle
    End Function

    <DllImport("kernel32.dll", SetLastError:=True)>
    Private Function GetFileInformationByHandle(handle As SafeFileHandle, ByRef info As FileInformation) As Boolean
    End Function

    Friend Function Identity(name As String) As Tuple(Of UInteger, UInteger, UInteger)
        Const openDirectory As UInteger = &H2000000UI ' FILE_FLAG_BACKUP_SEMANTICS
        Using handle = CreateFile(name, 0UI, FileShare.ReadWrite Or FileShare.Delete,
                                  IntPtr.Zero, FileMode.Open, openDirectory, IntPtr.Zero)
            If handle.IsInvalid Then
                Dim code = Marshal.GetLastWin32Error()
                If code = 2 OrElse code = 3 Then Return Nothing
                Throw New IOException($"Cannot identify {name}", New ComponentModel.Win32Exception(code))
            End If
            Dim info As New FileInformation
            If Not GetFileInformationByHandle(handle, info) Then
                Throw New IOException($"Cannot identify {name}", New ComponentModel.Win32Exception(Marshal.GetLastWin32Error()))
            End If
            Return Tuple.Create(info.Volume, info.IndexHigh, info.IndexLow)
        End Using
    End Function

    Friend Function SamePath(first As String, second As String) As Boolean
        Dim left = Path.GetFullPath(first), right = Path.GetFullPath(second)
        Do
            If String.Equals(left, right, StringComparison.OrdinalIgnoreCase) Then Return True
            Dim firstId = Identity(left), secondId = Identity(right)
            If firstId IsNot Nothing OrElse secondId IsNot Nothing Then Return Object.Equals(firstId, secondId)
            ' Neither file exists yet. Protect optional inputs by comparing their parents.
            If Not String.Equals(Path.GetFileName(left), Path.GetFileName(right), StringComparison.OrdinalIgnoreCase) Then Return False
            left = Path.GetDirectoryName(left)
            right = Path.GetDirectoryName(right)
        Loop While left IsNot Nothing AndAlso right IsNot Nothing
        Return False
    End Function

    Friend Sub ProtectGeneratorInputs(destination As String, inputDirectory As String, ParamArray inputs As String())
        Dim target = Path.GetFullPath(destination)
        If SamePath(Path.GetDirectoryName(target), inputDirectory) OrElse
            inputs.Any(Function(source) SamePath(source, target)) Then
            Throw New IOException($"Output overlaps generator inputs. Select a separate output directory: {target}")
        End If
    End Sub

    Friend Sub Write(destination As String, writeContent As Action(Of Stream),
                     Optional validate As Action(Of String) = Nothing, Optional preservePrevious As Boolean = False)
        Dim target = Path.GetFullPath(destination)
        Dim directoryPath = Path.GetDirectoryName(target)
        Directory.CreateDirectory(directoryPath)
        Dim staged = Path.Combine(directoryPath, ".winapp2-" & Guid.NewGuid().ToString("N") & ".tmp")
        Dim created = False
        Try
            Using output As New FileStream(staged, FileMode.CreateNew, FileAccess.Write, FileShare.None)
                created = True
                writeContent(output)
                output.Flush(True)
            End Using

            If validate IsNot Nothing Then validate(staged)
            If File.Exists(target) Then
                If (File.GetAttributes(target) And FileAttributes.ReparsePoint) <> 0 Then
                    Throw New IOException($"Refusing to replace a link: {target}")
                End If
                Dim backup = If(preservePrevious, target & "." & Guid.NewGuid().ToString("N") & ".bak", Nothing)
                File.Replace(staged, target, backup)
                If backup IsNot Nothing Then gLog($"Previous file preserved: {backup}")
            Else
                File.Move(staged, target)
            End If
            created = False
        Finally
            If created Then File.Delete(staged)
        End Try
    End Sub

End Module
