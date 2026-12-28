Option Strict On
Imports System.IO

' Publish only after writing, closing and validating a private file on the same volume.
Friend Module AtomicFile

    Friend Sub ProtectGeneratorInputs(destination As String, inputDirectory As String, ParamArray inputs As String())
        Dim target = Path.GetFullPath(destination)
        Dim inputRoot = Path.GetFullPath(inputDirectory).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
        If Path.GetDirectoryName(target).TrimEnd(Path.DirectorySeparatorChar).Equals(inputRoot, StringComparison.OrdinalIgnoreCase) OrElse
            inputs.Any(Function(source) Path.GetFullPath(source).Equals(target, StringComparison.OrdinalIgnoreCase)) Then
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
