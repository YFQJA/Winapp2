Option Strict On
Imports System.IO
Imports System.Text
Imports winapp2ool

<TestClass, DoNotParallelize>
Public Class SafetyRegressionTests

    Public Property TestContext As TestContext

    Private Function FreshDirectory() As String
        Return Directory.CreateDirectory(Path.Combine(TestContext.TestRunDirectory, Guid.NewGuid().ToString("N"))).FullName
    End Function

    Private Shared Function Parse(text As String) As iniFile2
        Using reader As New StreamReader(New MemoryStream(Encoding.UTF8.GetBytes(text)))
            Return iniFile2.FromStream(reader)
        End Using
    End Function

    <TestMethod>
    Public Sub SlotAliasesShareOneDirectoryAndOneFilename()
        Dim previous = commandLineHandler.cmdargs
        Try
            Dim dest As New iniFileChooser("untouched", "default.ini")
            Dim spec As New CliArgSpec("test")
            spec.WithFile(3, dest, "output")
            For Each args In {New String() {"-3f", "first.ini", "-3f", "second.ini"},
                              New String() {"-outputf", "first.ini", "-3f", "second.ini"},
                              New String() {"-3d", "first", "-outputd", "second"}}
                commandLineHandler.cmdargs = args.ToList()
                Assert.ThrowsException(Of ArgumentException)(Sub() spec.Parse())
                Assert.IsFalse(spec.HasExplicitName(dest))
                Assert.AreEqual("untouched", dest.Dir)
                Assert.AreEqual("default.ini", dest.Name)
            Next
            For Each args In {New String() {"-3d", "build.v2", "-3f", "selected.ini"},
                              New String() {"-3f", "selected.ini", "-outputd", "build.v2"},
                              New String() {"-3d", "build.v2", "-outputf", "selected.ini"}}
                commandLineHandler.cmdargs = args.ToList()
                spec.Parse()
                Assert.AreEqual(Path.GetFullPath("build.v2\selected.ini"), dest.Path())
                Assert.IsTrue(spec.HasExplicitName(dest))
            Next
            commandLineHandler.cmdargs = New String() {"-3d", "out\legacy.ini"}.ToList()
            spec.Parse()
            Assert.AreEqual(Path.GetFullPath("out\legacy.ini"), dest.Path())
            Assert.IsFalse(spec.HasExplicitName(dest))
        Finally
            commandLineHandler.cmdargs = previous
        End Try
    End Sub

    <TestMethod>
    Public Sub FileArgumentsCannotConsumeOptions()
        Dim previous = commandLineHandler.cmdargs
        Try
            For Each pair In {New String() {"-1f", "-3f"}, New String() {"-2d", "-3f"},
                              New String() {"-3d", "-nosave"}, New String() {"-3f", "-strict"},
                              New String() {"-outputf", "-strict"}, New String() {"-outputd", "-s"}}
                commandLineHandler.cmdargs = pair.ToList()
                Dim dest As New iniFileChooser("untouched", "default.ini")
                Dim spec As New CliArgSpec("test")
                spec.WithFile(1, dest).WithFile(2, dest).WithFile(3, dest, "output")
                Assert.ThrowsException(Of ArgumentException)(Sub() spec.Parse())
                Assert.IsFalse(spec.HasExplicitName(dest))
                Assert.AreEqual("untouched", dest.Dir)
                Assert.AreEqual("default.ini", dest.Name)
            Next
        Finally
            commandLineHandler.cmdargs = previous
        End Try
    End Sub

    <TestMethod>
    Public Sub DirectoryAloneCannotAuthorizeAnInPlaceSave()
        Dim previous = commandLineHandler.cmdargs
        Try
            For Each folder In {"out", ".", "sub\out", "\out"}
                Dim dest As New iniFileChooser("untouched", "default.ini")
                Dim spec As New CliArgSpec("test")
                spec.WithFile(3, dest)
                commandLineHandler.cmdargs = New String() {"-3d", folder}.ToList()
                spec.Parse()
                Assert.AreEqual(Path.GetFullPath(folder.TrimStart("\"c)), Path.GetFullPath(dest.Dir))
                Assert.IsFalse(spec.HasExplicitName(dest))
                commandLineHandler.cmdargs = New String() {"-3f", "selected.ini"}.ToList()
                spec.Parse()
                Assert.AreEqual("selected.ini", dest.Name)
                Assert.IsTrue(spec.HasExplicitName(dest))
                commandLineHandler.cmdargs.Clear()
                spec.Parse()
                Assert.IsFalse(spec.HasExplicitName(dest))
            Next
        Finally
            commandLineHandler.cmdargs = previous
        End Try
    End Sub

    <TestMethod>
    Public Sub CCDefaultsKeepTheInputSeparate()
        Assert.AreEqual("ccleaner.ini", CCDebugFile2.InitName)
        Assert.AreEqual("ccleaner-debugged.ini", CCDebugFile3.InitName)
    End Sub

    <TestMethod>
    Public Sub ScanDoesNotReorderRenumberOrMerge()
        Dim file As New winapp2file2(Parse(String.Join(vbCrLf, {
            "[Test *]", "Section=Test", "Detect=HKCU\Software\Test",
            "FileKey1=%AppData%\Test|*.log", "FileKey2=%AppData%\Test|*.tmp",
            "RegKey8=HKCU\Software\Z", "RegKey6=HKCU\Software\A"})))
        Dim before = file.ToWinapp2String()
        Dim all = RepairErrsFound
        Dim some = RepairSomeErrsFound
        Dim states = WinappDebug.Rules.Select(Function(r) New With {r.ShouldScan, r.ShouldRepair}).ToArray()
        Try
            RepairErrsFound = False
            RepairSomeErrsFound = False
            For Each rule In WinappDebug.Rules
                rule.turnOn()
            Next
            WinappDebug.Debug(file)
            Assert.IsTrue(WinappDebug.ErrorsFound > 0)
            Assert.AreEqual(before, file.ToWinapp2String(), "A scan changed the file")

            RepairSomeErrsFound = True
            WinappDebug.Debug(file)
            Dim after = file.ToWinapp2String()
            StringAssert.Contains(after, "RegKey1=HKCU\Software\A")
            StringAssert.Contains(after, "RegKey2=HKCU\Software\Z")
        Finally
            RepairErrsFound = all
            RepairSomeErrsFound = some
            For i = 0 To states.Length - 1
                WinappDebug.Rules(i).ShouldScan = states(i).ShouldScan
                WinappDebug.Rules(i).ShouldRepair = states(i).ShouldRepair
            Next
        End Try
    End Sub

    <TestMethod>
    Public Sub DuplicateSectionsFailBeforeWriting()
        Dim failure = Assert.ThrowsException(Of InvalidDataException)(
            Sub() Parse("[Foo *]" & vbCrLf & "Key=first" & vbCrLf & "[foo *]" & vbCrLf & "Key=second"))
        StringAssert.Contains(failure.Message, "[foo *]")
        StringAssert.Contains(failure.Message, "line 3")
    End Sub

    <TestMethod>
    Public Sub DirectoryNamesAreNotRecursionFlags()
        Dim oldRepair = RepairErrsFound
        Try
            RepairErrsFound = True
            For Each value In {"C:\RECURSE\A|*", "C:\REMOVESELF\Logs|*.log", "C:\Logs|*|RECURSE|BAD"}
                Dim result As New EntryLintResult("Test")
                Dim key As New iniKey2("FileKey1=" & value)
                WinappDebug.pFileKey(result, key)
                Assert.AreEqual(value, key.Value)
                If value.EndsWith("|BAD", StringComparison.Ordinal) Then
                    Assert.IsTrue(result.Errors.Any(Function(e) e.Message.Contains("Too many pipe")))
                End If
            Next
        Finally
            RepairErrsFound = oldRepair
        End Try
    End Sub

    <TestMethod>
    Public Sub FailedWritesLeaveExistingBytesIntact()
        Dim root = FreshDirectory()
        Dim target = iniFile2.Empty(root, "target.ini")
        File.WriteAllText(target.Path(), "original")
        Assert.ThrowsException(Of IOException)(
            Sub() AtomicFile.Write(target.Path(),
                Sub(stream)
                    stream.WriteByte(1)
                    Throw New IOException("simulated partial write")
                End Sub))
        Using locked = File.Open(target.Path(), FileMode.Open, FileAccess.Read, FileShare.None)
            Assert.ThrowsException(Of IOException)(Sub() target.OverwriteToFile("replacement"))
        End Using
        Assert.AreEqual("original", File.ReadAllText(target.Path()))
        Assert.AreEqual(1, Directory.GetFiles(root).Length)
        target.OverwriteToFile("new")
        Assert.AreEqual("new", File.ReadAllText(target.Path()))
    End Sub

    <TestMethod>
    Public Sub FailedOrIncompleteDownloadsPreserveLastGoodRelease()
        Dim root = FreshDirectory()
        Dim input = Path.Combine(root, "Winapp2.ini")
        Dim url = New Uri(input).AbsoluteUri
        Dim target As New iniFileChooser(root, "installed.ini")
        File.WriteAllText(target.Path(), "original")
        Dim header = "; Version: 261121" & vbCrLf & "; # of entries: "
        Dim body = vbCrLf & "[Test *]" & vbCrLf & "FileKey1=%Temp%|*.tmp" & vbCrLf
        Assert.IsFalse(downloadr.download(target, url, prompt:=False, quietly:=True))
        Assert.AreEqual("original", File.ReadAllText(target.Path()))
        For Each invalid In {"", "<html>unavailable</html>", header & "2" & body,
                             header & "1" & body.TrimEnd(),
                             header & "1" & vbCrLf & "[Test *]" & vbCrLf & "Section=Test" & vbCrLf,
                             header & "1" & body.Replace("[Test *]", "[Test *"),
                             header & "1" & body.Replace("%Temp%|*.tmp", "no-pipe"),
                             header & "1" & body.Replace("%Temp%|*.tmp", "%Temp%|  "),
                             header & "1" & body & "FileKey2=%Temp%|*|RECUR" & vbCrLf}
            File.WriteAllText(input, invalid)
            Assert.IsFalse(downloadr.download(target, url, prompt:=False, quietly:=True))
            Assert.AreEqual("original", File.ReadAllText(target.Path()))
        Next
        File.WriteAllText(input, header & "1" & body & "FileKey2=%AppData%\Example\" & vbCrLf)
        Assert.IsTrue(downloadr.download(target, url, prompt:=False, quietly:=True), logger.toString())
        Assert.AreEqual(File.ReadAllText(input), File.ReadAllText(target.Path()))
        Dim backup = Directory.GetFiles(root, "*.bak").Single()
        Assert.AreEqual("original", File.ReadAllText(backup))
        Assert.AreEqual(3, Directory.GetFiles(root).Length)
    End Sub

    <TestMethod>
    Public Sub SystemNinjaUsesRulesAndLeavesIniAlone()
        Dim previous = CurrentWinappFlavor
        Try
            CurrentWinappFlavor = WinappFlavor.SystemNinja
            Assert.AreEqual("winapp2.rules", getLocalWinappName())
            StringAssert.EndsWith(getWinappLink(), "/Winapp2.rules")
            CurrentWinappFlavor = WinappFlavor.CCleaner
            Assert.AreEqual("winapp2.ini", getLocalWinappName())
        Finally
            CurrentWinappFlavor = previous
        End Try
    End Sub

    <TestMethod>
    Public Sub FailedLaunchRestoresOnlyTheSelectedCopy()
        Dim root = FreshDirectory()
        Dim source = Path.Combine(root, "candidate.txt")
        Dim running = Path.Combine(root, "selected.txt")
        File.WriteAllText(source, "new")
        File.WriteAllText(running, "old")
        Assert.ThrowsException(Of IOException)(
            Sub() updater.InstallStagedTool(source, running,
                Sub(target)
                    Assert.AreEqual(running, target)
                    Assert.AreEqual("new", File.ReadAllText(target))
                    Throw New IOException("simulated launch failure")
                End Sub))
        Assert.AreEqual("old", File.ReadAllText(running))
        Assert.AreEqual("old", File.ReadAllText(Directory.GetFiles(root, "*.bak").Single()))
        Assert.AreEqual(2, Directory.GetFiles(root).Length)
    End Sub

    <TestMethod>
    Public Sub FailedLaunchNeverRollsBackAnotherWritersFile()
        For Each newIdentity As Boolean In {False, True}
            Dim root = FreshDirectory()
            Dim source = Path.Combine(root, "candidate.txt")
            Dim running = Path.Combine(root, "selected.txt")
            File.WriteAllText(source, "new")
            File.WriteAllText(running, "old")
            Dim failure = Assert.ThrowsException(Of IOException)(
                Sub() updater.InstallStagedTool(source, running,
                    Sub(target)
                        If newIdentity Then
                            ' Same bytes but a new file identity.
                            File.WriteAllText(source, "new")
                            File.Replace(source, target, Nothing)
                        Else
                            File.WriteAllText(target, "changed")
                        End If
                        Throw New IOException("simulated launch failure")
                    End Sub))
            StringAssert.Contains(failure.Message, "target changed")
            Assert.AreEqual(If(newIdentity, "new", "changed"), File.ReadAllText(running))
            Assert.AreEqual("old", File.ReadAllText(Directory.GetFiles(root, "*.bak").Single()))
            Assert.AreEqual(2, Directory.GetFiles(root).Length)
        Next
    End Sub

    <TestMethod>
    Public Sub SuspiciousSuffixNeverBecomesARecursiveRule()
        Dim repair = RepairErrsFound
        Dim flags = WinappDebug.Rules(4)
        Dim scan = flags.ShouldScan, fix = flags.ShouldRepair
        Try
            RepairErrsFound = True
            flags.turnOn()
            For Each value In {"%UserProfile%\Documents|*REMOVESELF", "%AppData%\Logs|*.logRECURSE", "C:\RECURSE\A|*REMOVESELF"}
                Dim result As New EntryLintResult("Test")
                Dim key As New iniKey2("FileKey1=" & value)
                WinappDebug.pFileKey(result, key)
                Assert.AreEqual(value, key.Value)
                Assert.IsTrue(result.Errors.Any(Function(e) e.Message.Contains("Review the pattern manually")))
            Next
        Finally
            RepairErrsFound = repair
            flags.ShouldScan = scan
            flags.ShouldRepair = fix
        End Try
    End Sub

    <TestMethod>
    Public Sub ScanOnlyLeavesOriginalBytesAndExistingOutputUntouched()
        Dim root = FreshDirectory()
        Dim input = Path.Combine(root, "input.ini")
        Dim output = Path.Combine(root, "other.ini")
        Dim text = String.Join(vbLf, {"; original preamble", "[Sample *]", "Section=Test",
                                "; keep this comment here", "RegKey8=HKCU\Software\Z", "RegKey6=HKCU\Software\A",
                                "Detect=HKCU\Software\Test"})
        File.WriteAllText(input, text, New UTF8Encoding(True))
        File.WriteAllText(output, "existing output")
        Dim original = File.ReadAllBytes(input)
        Dim previousInput = winappDebugFile1, previousOutput = winappDebugFile3
        Dim save = SaveChanges, quiet = SuppressOutput
        Dim all = RepairErrsFound, some = RepairSomeErrsFound
        Dim states = WinappDebug.Rules.Select(Function(r) New With {r.ShouldScan, r.ShouldRepair}).ToArray()
        Try
            SuppressOutput = True
            SaveChanges = True
            RepairErrsFound = False
            RepairSomeErrsFound = False
            For Each rule In WinappDebug.Rules
                rule.turnOn()
            Next
            winappDebugFile1 = New iniFileChooser(root, "input.ini")
            winappDebugFile3 = New iniFileChooser(root, "input.ini")
            WinappDebug.InitDebug()
            CollectionAssert.AreEqual(original, File.ReadAllBytes(input))
            winappDebugFile3 = New iniFileChooser(root, "other.ini")
            WinappDebug.InitDebug()
            Assert.AreEqual("existing output", File.ReadAllText(output))
            RepairErrsFound = True
            WinappDebug.InitDebug()
            StringAssert.Contains(File.ReadAllText(output), "RegKey1=HKCU\Software\A")
            CollectionAssert.AreEqual(original, File.ReadAllBytes(input))
        Finally
            winappDebugFile1 = previousInput
            winappDebugFile3 = previousOutput
            SuppressOutput = quiet
            SaveChanges = save
            RepairErrsFound = all
            RepairSomeErrsFound = some
            For i = 0 To states.Length - 1
                WinappDebug.Rules(i).ShouldScan = states(i).ShouldScan
                WinappDebug.Rules(i).ShouldRepair = states(i).ShouldRepair
            Next
        End Try
    End Sub

    <TestMethod>
    Public Sub ReselectedCCInputOrReferenceMustNotBeOverwritten()
        Dim root = FreshDirectory()
        Dim original = Path.Combine(root, "missing.ini")
        Dim selected = Path.Combine(root, "ccleaner-debugged.ini")
        File.WriteAllText(selected, "; keep" & vbLf & "[Options]" & vbLf & "Z=1")
        Dim bytes = File.ReadAllBytes(selected)
        Dim loaded = iniFile2.FromFile(selected)
        Dim quiet = SuppressOutput
        Try
            SuppressOutput = True
            Assert.ThrowsException(Of IOException)(Sub() CCiniDebug.ConfirmCCOutput(selected, loaded, Nothing, Nothing))
            Assert.ThrowsException(Of IOException)(Sub() CCiniDebug.ConfirmCCOutput(selected, loaded, Nothing, original))
            Assert.ThrowsException(Of IOException)(Sub() CCiniDebug.ConfirmCCOutput(selected, loaded, loaded, selected))
            Assert.IsTrue(CCiniDebug.ConfirmCCOutput(selected, loaded, Nothing, selected))
            Assert.IsTrue(CCiniDebug.ConfirmCCOutput(Path.Combine(root, "separate.ini"), loaded, Nothing, Nothing))
            CollectionAssert.AreEqual(bytes, File.ReadAllBytes(selected))
        Finally
            SuppressOutput = quiet
        End Try
    End Sub

    <TestMethod>
    Public Sub SelfUpdateDoesNotReplayItsOwnRequest()
        Assert.AreEqual("", updater.UpdateArguments(Nothing))
        Assert.AreEqual("", updater.UpdateArguments({"-s", "-download", "winapp2ool"}))
        Dim original = {"-s", "-AutoUpdate", "-debug", "-1d", "C:\two words\", "-autoupdate"}
        Dim escaped = ChrW(34)
        Dim expected = String.Join(" ", {"-s", "-debug", "-1d", "C:\two words\\"}.Select(Function(x) escaped & x & escaped))
        Assert.AreEqual(expected, updater.UpdateArguments(original))
        Assert.IsTrue(updater.IsNewerToolVersion("1.7.9.9999", "1.7.10.1"))
        Assert.IsFalse(updater.IsNewerToolVersion("", "1.7.10.1"))
        Assert.IsFalse(updater.IsNewerToolVersion("1.7.10.1", "1.7.9.9999"))
    End Sub

    <TestMethod>
    Public Sub IncompleteOrUnframedTransfersFailClosed()
        Assert.ThrowsException(Of InvalidDataException)(Sub() downloadr.CheckTransfer(32, "40", Nothing))
        Assert.ThrowsException(Of InvalidDataException)(Sub() downloadr.CheckTransfer(32, Nothing, Nothing))
        Assert.ThrowsException(Of InvalidDataException)(Sub() downloadr.CheckTransfer(0, "0", Nothing))
        downloadr.CheckTransfer(32, "32", Nothing)
        downloadr.CheckTransfer(32, Nothing, "chunked")
    End Sub

    <TestMethod>
    Public Sub TheDestinationNameCannotRequestASelfUpdate()
        Dim program = Path.Combine(Environment.CurrentDirectory, "winapp2ool.exe")
        Assert.IsTrue(Downloader.IsToolUpdate(Downloader.toolExeLink(), program))
        Assert.IsFalse(Downloader.IsToolUpdate(Downloader.toolExeLink(), Path.Combine(FreshDirectory(), "winapp2ool.exe")))
        Assert.IsFalse(Downloader.IsToolUpdate(Downloader.readMeLink, "readme.txt"))
        Assert.ThrowsException(Of InvalidDataException)(Sub() Downloader.IsToolUpdate(Downloader.readMeLink, program))
        Assert.ThrowsException(Of InvalidDataException)(Sub() Downloader.IsToolUpdate(Downloader.wa3link, "WINAPP2OOL.EXE"))
    End Sub

    <TestMethod>
    Public Sub FlavorizationUsesGlobalOperationsWithoutPublishingIntermediateData()
        Dim previous = RecognizeGlobalSections
        Dim folder = FreshDirectory()
        Dim original = Parse("[One *]" & vbCrLf & "Section=Test" & vbCrLf & "[Two *]" & vbCrLf & "Section=Test")
        Dim mapping = Parse("[*]" & vbCrLf & "Author=Winapp2.ini Project")
        Dim destination = iniFile2.Empty(folder, "protected.ini")
        File.WriteAllText(destination.Path(), "previous")
        Dim output As New MenuSection
        Try
            RecognizeGlobalSections = False
            Flavorize(original, destination, output, additionsFile:=mapping, isWinapp:=False, publish:=False)
            Assert.AreEqual("previous", File.ReadAllText(destination.Path()))
            Assert.IsFalse(RecognizeGlobalSections)
            Assert.AreEqual(2, original.Count)
            For Each entry In original
                Assert.AreEqual("Winapp2.ini Project", entry.Keys.GetKey("Author").Value)
            Next
        Finally
            RecognizeGlobalSections = previous
        End Try
    End Sub

    <TestMethod>
    Public Sub IndividualRepairOptOutSurvivesReload()
        Dim settings = SettingsFile2
        Dim all = RepairErrsFound
        Dim some = RepairSomeErrsFound
        Dim changed = ScanSettingsChanged
        Dim states = WinappDebug.Rules.Select(Function(r) New With {r.ShouldScan, r.ShouldRepair}).ToArray()
        Try
            SettingsFile2 = Parse("[WinappDebug]" & vbCrLf & "Slashes_Scan=True" & vbCrLf & "Slashes_Repair=False" &
                                 vbCrLf & "Casing_Scan=False" & vbCrLf & "Casing_Repair=True")
            RepairErrsFound = True
            RepairSomeErrsFound = False
            advSettings.resetScanSettings()
            lintsettingshandler.LoadLintRulesFromSettings2()
            Dim slashes = WinappDebug.Rules.Single(Function(r) r.LintName = "Slashes")
            Assert.IsTrue(slashes.ShouldScan)
            Assert.IsFalse(slashes.fixFormat())
            Assert.IsFalse(WinappDebug.Rules.Single(Function(r) r.LintName = "Casing").ShouldRepair)
            Assert.IsTrue(WinappDebug.Rules.Single(Function(r) r.LintName = "Flags").fixFormat())
            Dim value As New iniKey2("FileKey1=%Temp%\Demo\|*.tmp")
            WinappDebug.pFileKey(New EntryLintResult("Demo"), value)
            Assert.AreEqual("%Temp%\Demo\|*.tmp", value.Value)
        Finally
            SettingsFile2 = settings
            RepairErrsFound = all
            RepairSomeErrsFound = some
            ScanSettingsChanged = changed
            For i = 0 To states.Length - 1
                WinappDebug.Rules(i).ShouldScan = states(i).ShouldScan
                WinappDebug.Rules(i).ShouldRepair = states(i).ShouldRepair
            Next
        End Try
    End Sub

    <TestMethod>
    Public Sub SemanticGateKeepsOrdinallyDistinctSectionNames()
        Dim text = "[SECTION]" & vbCrLf & "Key=first" & vbCrLf & "[SE" & ChrW(&HAD) & "CTION]" & vbCrLf & "Key=second"
        Dim source = Parse(text)
        Assert.AreEqual(2, source.Count)
        Dim units = CollectSemanticUnits(source)
        Assert.AreEqual(2, units.Count)
        Dim result = Parse("[SE" & ChrW(&HAD) & "CTION]" & vbCrLf & "Key=second")
        Assert.IsTrue(FindSemanticLosses(units, CollectSemanticUnits(result)).Count > 0)
    End Sub

End Class
