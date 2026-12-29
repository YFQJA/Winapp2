"""Run with a freshly built tool. All writable targets are unique, synthetic test files."""
import argparse
import os
from pathlib import Path
import shutil
import subprocess
import tempfile

REPO = Path(__file__).resolve().parents[2]
CATALOGS = ("BrowserBuilder", "UWP", "EntryBuilder", "Scaffolds", "CCleaner", "CCleaner7",
            "FluentCleaner", "BleachBit", "Tron", "SystemNinja")
SENTINELS = ("winapp2-local.ini", "winapp2ool.ini", "winapp2.rules", "winapp2-cc.old",
             "winapp2-old.old", "winapp2.ini", "diff.txt", "diffsummary.txt", "Verify/custom.txt",
             "Parity/Existing/custom.txt", "Entries/user.md")


def run(cwd, *args, success=True):
    proc = subprocess.run(args, cwd=cwd, env=dict(os.environ, __COMPAT_LAYER="RunAsInvoker"),
                          stdin=subprocess.DEVNULL, stdout=subprocess.PIPE, stderr=subprocess.STDOUT,
                          timeout=180)
    if (proc.returncode == 0) != success:
        raise AssertionError((args, proc.returncode, proc.stdout[-2000:]))
    return proc.stdout


def require(condition, detail):
    if not condition:
        raise AssertionError(detail)


def sections(lines):
    result = {}
    for line in lines:
        if line.startswith("["):
            require(line not in result, line)
            result[line] = []
        elif line and not line.startswith(";") and "=" in line:
            result[next(reversed(result))].append(line.lower())
    return result


def check_scope(entries):
    for absent in ("Multi Password Recovery", "NT Registry Optimizer", "Registry Corrector",
                   "Vizzed Retro Game Room", "Baldur's Gate II: Enhanced Edition", "Breevy",
                   "FreeCommander XE", "Hulubulu Advanced Renamer", "PhraseExpress", "TEdit"):
        require(f"[{absent} *]" not in entries, absent)
    for keep in ("Notepad++ - Backups & Unsaved Files", "Spybot Search and Destroy Backups",
                 "Xara WebDesigner Backups"):
        require(f"[{keep} *]" in entries, keep)
    forbidden = {
        "Windows Notepad": (r"\localstate\*state", r"\tabstate"),
        "Windows Printing": (r"\spool\printers|",),
        "Windows Language Libraries": ("%systemdrive%|",),
        "Windows PowerShell": ("powershell_ise",),
        "Windows Image Acquisition": ("userscanprofiles", "regkey"),
        "Stardock ObjectDock Plus": (r"\stardock|",),
        "Rkill": ("*rkill*.*",),
        "Realtek": (r"%programfiles%\temp|",),
        "TVersity": ("*.1;", "*.2;", "*.3;"),
        "Snagit": ("*.snagx", r"\snagit\.metadata"),
        "Steam Games": (r"\downloads|", r"\downloading|"),
        "Stellaris": (r"\screenshots|",),
        "LibreOffice": (r"\user\backup|",),
        "PHPStorm": (r"\localhistory|",),
        "Zoner Photo Studio": ("originalsrepository",),
        "Roxio Creator Pro": ("music disc creator|",),
        "Samsung Kies": (r"\backup|",),
        "Tipard Total Media Converter": (r"\tipard *|",),
        "Tipard Video Converter": (r"\tipard *|",),
        "Apowersoft Photo Viewer": (r"\screenshots|",),
        "BlueStacks": ("_screenshot_",),
        "CyberLink PowerDirector": (r"\autosave|", "snapshot(", r"\mytitles|"),
        "Driver Cleaner.NET": (r"\backup|",),
        "DriverMax": (r"\backup|",),
        "DVD-Ranger": (r"\screenshots|",),
        "Dying Light": (r"\screenshots|",),
        "Foobar2000": (r"\autobackup|",),
        "Garmin Express": (r"\backups",),
        "Hearts of Iron IV": (r"\_backup_",),
        "Jetbrains IntelliJ IDEA": (r"\localhistory|",),
        "Jetbrains WebStorm": (r"\localhistory|",),
        "Kingsoft Office": (r"\backup|", "*.bak"),
        "MAGIX ACID Pro": ("*.bak",),
        "Rainlendar 2": (r"\backups|",),
    }
    for name in ("Microsoft PC Manager", "Microsoft Outlook For Windows"):
        forbidden[name] = ("login data*", "cookies*", r"\sessions|", "bookmarks.bak", "autofill*")
    for name in ("Windows Clock", "Windows Widgets", "Twitter", "Samsung Live Message"):
        forbidden[name] = (r"\localstate|*",)
    for name, patterns in forbidden.items():
        current = entries[f"[{name} *]"]
        require(any(x.startswith(("filekey", "regkey")) for x in current), name)
        for pattern in patterns:
            require(not any(pattern in x for x in current), (name, pattern))


def inspect_rules(root):
    rules = [root / "Winapp2.ini", *sorted((root / "Non-CCleaner").rglob("Winapp2.ini")),
             root / "Non-CCleaner/SystemNinja/Winapp2.rules"]
    require(len(rules) == 7, rules)
    for rule in rules:
        lines = rule.read_text(encoding="utf-8-sig").splitlines()
        entries = sections(lines)
        check_scope(entries)
        chat = entries["[Miranda IM Chat Logs *]"]
        require(any(x.startswith("warning=") and "chat history" in x for x in chat), rule)
        if rule.parent.name == "FluentCleaner":
            require([x for x in chat if x.startswith("default=")] == ["default=false"], chat)
        active = [line.lower() for line in lines if not line.startswith(";")]
        count = sum(line.startswith("[") for line in active)
        require(count > 0 and int(lines[1].split(":")[-1].replace(",", "")) == count, rule)
        values = [line.split("=", 1)[1] for line in active if line.startswith("filekey")]
        for danger in (r"%UserProfile%\Documents\Tencent Files|", r"FarmingSimulator*\savegame",
                       r"Miranda IM\Profiles|", r"Microsoft\Templates|",
                       r"Microsoft\Document Building Blocks|"):
            require(not any(danger.lower() in v for v in values), (rule, danger))
        for keep in (r"%ProgramData%\Tencent Files\QQ\Misc|*", r"FarmingSimulator*\shader_cache|",
                     r"Miranda IM\Profiles\*\Logs\Chat|*", r"Microsoft\Office|*.tmp"):
            require(any(keep.lower() in v for v in values), (rule, keep))
        print(rule.relative_to(root), count)
    extension = (REPO / "Winapp3/Winapp3.ini").read_text(encoding="utf-8-sig").splitlines()
    require(not any(x.lower().startswith("filekey") and "=%systemdrive%|" in x.lower() and
                    x.lower().endswith("|recurse") for x in extension), "full-drive recursion")
    require(sum(x.startswith("[") for x in extension) == int(extension[1].split(":")[-1]), "Winapp3 count")


    extra = sections(extension)
    for name in ("PicView", "MailStore Home", "X-NetStat", "ASCOMP Cleaning Suite Professional",
                 "OneSafe PC Cleaner", "WinThruster", "Trimto", "HiView", "Recovery Toolbox for Word",
                 "PowerPoint Repair Toolbox"):
        require(f"[{name} Languages *]" not in extra, name)
    containers = extra["[Firefox Containers *]"]
    require("section=dangerous firefox" in containers and any(x.startswith("warning=") for x in containers),
            "Firefox containers must not enter the ordinary browser group")
    databases = [x for x in extra["[Firefox Indexed Databases Extended *]"] if x.startswith("filekey")]
    require(len(databases) == 9 and all(r"\storage\default\http*\idb|" in x for x in databases), databases)
    require(not any(r"\localcache|*" in x for x in extra["[All App Packages *]"]), "package profiles")
    require(not any(r"\presets|" in x or r"\resources|" in x for x in extra["[VEGAS Pro Languages *]"]),
            "video presets")
    for keep in ("Apple MobileSync Backups", "Notepad++ Backups", "CCleaner 32-bit Removal",
                 "CCleaner 64-bit Removal"):
        require(f"[{keep} *]" in extra, keep)


def network_cases(root, tool):
    offline = root / "offline"
    offline.mkdir()
    sentinel = offline / "winapp2.ini"
    sentinel.write_bytes(b"keep")
    for idx, args in enumerate((("-s", "-trim", "-d"), ("-trim", "-d"), ("-s", "-2", "-D"),
                                ("-s", "-download", "winapp2"), ("-download", "winapp2ool"),
                                ("-s", "-cc7patcher"))):
        folder = offline / str(idx)
        folder.mkdir()
        local = folder / sentinel.name
        shutil.copy2(sentinel, local)
        err = run(folder, tool, "-offline", "-writelog", *args, success=False)
        log = (folder / "winapp2ool.log").read_bytes()
        require(b"Offline mode: a download" in err and b"Offline mode: a download" in log, args)
        require(b"Attempting to connect" not in log and local.read_bytes() == b"keep", args)
    cmd = [tool, "-s", "-offline", "-writelog"]
    data = ("[Local *]\nLangSecRef=3024\nDetectFile=" + str(offline) +
            "\nFileKey1=%Temp%\\Winapp2Fixture|*.tmp\n").encode()
    (offline / "local.ini").write_bytes(data)
    (offline / "ccleaner.ini").write_bytes(b"[Options]\nZ=1\n")
    run(offline, *cmd, "-trim", "-1f", "local.ini", "-3f", "trimmed.ini")
    run(offline, *cmd, "-diff", "-d", success=False)
    run(offline, *cmd, "-diff", "-d", "-1f", "local.ini", "-2f", "local.ini", "-4f", "summary.txt")
    run(offline, *cmd, "-cc7patcher", "-nodownload", "-1f", "local.ini", "-2f", "ccleaner.ini",
        "-3f", "patched.ini")
    require((offline / "local.ini").read_bytes() == data, "local input changed")
    for output in ("trimmed.ini", "summary.txt", "patched.ini"):
        require((offline / output).stat().st_size > 0, output)
    require(b"Attempting to connect" not in (offline / "winapp2ool.log").read_bytes(), "local probe")
    # No matches must not replace the original with a header-only file.
    local = offline / "local.ini"
    no_match = data.replace(str(offline).encode(), str(offline / "absent").encode())
    local.write_bytes(no_match)
    run(offline, *cmd, "-trim", "-1f", local.name, "-3f", local.name, success=False)
    require(local.read_bytes() == no_match, "an empty local trim erased the input")
    local.write_bytes(data)
    run(offline, *cmd, "-trim", "-1f", local.name, "-3f", local.name)
    require(b"[Local *]" in local.read_bytes(), "a valid in-place trim failed")
    print("Offline downloads refused without probing, local Trim, Diff and CC7 still work")


def cc7_and_browser_cases(root, tool):
    cwd = root / "cc7-browser"
    cwd.mkdir()
    cmd = [tool, "-s", "-offline"]
    cc7 = [*cmd, "-cc7patcher", "-nodownload"]
    rules = cwd / "local.ini"
    settings = cwd / "settings.ini"
    out = cwd / "out.ini"
    original = b"[Options]\r\nZ=1\r\n\r\n[Previous *]\r\nAuthor=Winapp2.ini Project\r\nFileKey1=%TEMP%\\Dummy|*.tmp\r\n"
    sample = b"[Sample *]\nLangSecRef=3024\nDetectFile=%Temp%\nFileKey1=%Temp%\\Sample|*.tmp\n"
    out.write_bytes(b"previous results")
    for rule_bytes, settings_bytes in (
            (None, original), (sample, None), (b"", original), (sample, b""),
            (b"broken text\n", original), (sample, b"broken text\n"),
            (sample, original + b"[Unclosed\nKey=1\n"),
            (b"[Empty]\n", original), (sample, b"[Options]\ninvalid\n"),
            (b"[Invalid *]\nDetectFile=%TEMP%\n", original),
            (b"[Invalid *]\nFileKey1=no-pipe\n", original),
            (sample, b"[Stale *]\nAuthor=Winapp2.ini Project\nFileKey1=%Temp%|*.tmp\n")):
        rules.write_bytes(rule_bytes if rule_bytes is not None else sample)
        settings.write_bytes(settings_bytes if settings_bytes is not None else original)
        inputs = ["-1f", rules.name if rule_bytes is not None else "missing.ini",
                  "-2f", settings.name if settings_bytes is not None else "missing.ini"]
        before = (rules.read_bytes(), settings.read_bytes(), out.read_bytes())
        run(cwd, *cc7, *inputs, "-3f", out.name, success=False)
        require(before == (rules.read_bytes(), settings.read_bytes(), out.read_bytes()), "invalid CC7 input wrote data")
    settings.write_bytes(original)
    rules.write_bytes(sample)
    args = [*cc7, "-1f", rules.name, "-2f", settings.name]
    run(cwd, *args, "-3f", rules.name, success=False)
    require(rules.read_bytes() == sample, "CC7 overwrote the source rules")
    absent = cwd / "no-match"
    rules.write_bytes(sample.replace(b"%Temp%\n", str(absent).encode() + b"\n"))
    run(cwd, *args, "-trim", "-3f", settings.name, success=False)
    require(settings.read_bytes() == original, "an empty trim erased installed entries")
    rules.write_bytes(sample)
    run(cwd, *args, "-3f", settings.name)
    patched = settings.read_bytes()
    require(b"[Options]" in patched and b"Z=1" in patched and b"[Sample *]" in patched
            and b"[Previous *]" not in patched, "CC7 did not update the requested settings")
    folder_only = b"FileKey2=%LocalAppData%\\Example\\"
    rules.write_bytes(sample + folder_only + b"\n")
    settings.write_bytes(original)
    run(cwd, *args, "-3f", out.name)
    require(folder_only in out.read_bytes().splitlines(), "directory-only CC7 path changed")
    require(settings.read_bytes() == original, "CC7 output selection was ignored")

    folder = cwd / "inputs"
    folder.mkdir()
    for name in ("chromium.ini", "gecko.ini"):
        shutil.copy2(REPO / "Assembler/BrowserBuilder" / name, folder / name)
    for suffix in ("additions", "section_removals", "name_removals", "value_removals",
                   "section_replacements", "key_replacements"):
        (folder / f"browser_{suffix}.ini").write_bytes(b"; Sample Additional Rules\r\n")
    saved = {p.name: p.read_bytes() for p in folder.iterdir()}
    browser = [*cmd, "-browserbuilder", "-1d", folder, "-2d", folder, "-2f"]
    for name in saved:
        err = run(cwd, *browser, name.upper(), success=False)
        require(b"overlaps an input" in err, name)
    require(saved == {p.name: p.read_bytes() for p in folder.iterdir()}, "BrowserBuilder changed an input")
    run(cwd, *browser, "built.ini")
    built = (folder / "built.ini").read_text(encoding="utf-8-sig").splitlines()
    count = sum(line.startswith("[") for line in built)
    require(count > 0 and count == int(built[0].split(":")[-1].replace(",", "")), "invalid browser output")
    require(all((folder / name).read_bytes() == data for name, data in saved.items()), "input drift")
    print(f"Invalid CC7 inputs refused, valid settings preserved, eight browser inputs protected, {count} entries")


def flavor_cases(root, tool):
    cwd = root / "flavors"
    cwd.mkdir()
    original = b"[Old *]\nLangSecRef=3021\nDetectFile=%Temp%\nFileKey1=%Temp%\\Fixture|*.tmp\n"
    (cwd / "old.ini").write_bytes(original)
    (cwd / "empty.ini").write_bytes(b"; no sections\n")
    (cwd / "drop.ini").write_bytes(b"[Old *]\n")
    (cwd / "header.ini").write_bytes(b"[Replacement *]\n; no keys\n")
    (cwd / "clear.ini").write_bytes(original)
    (cwd / "action.ini").write_bytes(b"[Old *]\nFileKey1=x\n")
    (cwd / "add.ini").write_bytes(original.replace(b"Old", b"New"))
    target = cwd / "result.ini"
    for flags in ([], ["-nowinapp"]):
        cmd = [tool, "-s", "-offline", "-flavorize", *flags, "-2f", target.name]
        invalid = [["-1f", "empty.ini"], ["-1f", "header.ini"], ["-1f", "old.ini", "-3f", "drop.ini"],
                   ["-1f", "old.ini", "-3f", "drop.ini", "-8f", "header.ini"],
                   ["-1f", "old.ini", "-4f", "clear.ini"]]
        if not flags:
            invalid.append(["-1f", "old.ini", "-4f", "action.ini"])
            # A nonempty key is not enough to replace the last usable rule.
            for i, action in enumerate((
                r"FileKey1=|*.tmp", r"FileKey1=%Temp%\Fixture|;;|RECURSE",
                r"F1ileKey=%Temp%\Fixture|*.tmp", r"RegKey1=|Value",
                r"RegKey1=HKCU\|Value", r"RegKey1=Unknown\Fixture",
            )):
                bad = f"invalid-{i}.ini"
                (cwd / bad).write_text("[New *]\n" + action + "\n", encoding="utf-8")
                invalid.append(["-1f", "old.ini", "-3f", "drop.ini", "-8f", bad])
            reg = b"[Registry *]\nregkey1=HKCU\\Software\\Fixture|Value\n"
            (cwd / "registry.ini").write_bytes(reg)
            run(cwd, *cmd, "-1f", "old.ini", "-3f", "drop.ini", "-8f", "registry.ini")
            require(b"hkcu\\software\\fixture|value" in target.read_bytes().lower(),
                    "registry-only replacement was lost")
        else:
            run(cwd, *cmd, "-1f", "old.ini", "-4f", "action.ini")
            require(b"DetectFile=" in target.read_bytes() and b"FileKey1=" not in target.read_bytes(),
                    "plain INI should allow settings without actions")
        for args in invalid:
            target.write_bytes(b"preserve me")
            run(cwd, *cmd, *args, success=False)
            require(target.read_bytes() == b"preserve me", (flags, args))
        run(cwd, *cmd, "-1f", "old.ini", "-3f", "drop.ini", "-8f", "add.ini")
        result = sections(target.read_text(encoding="utf-8-sig").splitlines())
        require(list(result) == ["[New *]"] and r"filekey1=%temp%\fixture|*.tmp" in result["[New *]"],
                (flags, result))
        run(cwd, *cmd, "-1f", "old.ini", "-8f", "empty.ini")
        require(b"[Old *]" in target.read_bytes(), "empty optional correction changed the base")
    require((cwd / "old.ini").read_bytes() == original, "flavorization changed its input")


def generator_cases(root, tool):
    cwd = root / "generators"
    cwd.mkdir()
    for child in ("inputs", "output", "empty", "AppInfo"):
        (cwd / child).mkdir()
    cmd = [tool, "-s", "-offline"]
    source = cwd / "inputs/A.ini"
    data = b"[A *]\nLangSecRef=3024\nDetectFile=%Temp%\nFileKey1=%Temp%\\Test|*.tmp\n"
    source.write_bytes(data)
    target = cwd / "output/result.ini"
    target.write_bytes(b"old output")
    output = ["-2d", r"\output", "-2f", "result.ini"]
    for flag in ([], ["-split"]):
        run(cwd, *cmd, "-entrybuilder", *flag, "-1d", r"\inputs", "-2d", r"\inputs", "-2f", "A.ini",
            success=False)
        require(source.read_bytes() == data and list(source.parent.iterdir()) == [source], "bucket overwrite")
    run(cwd, *cmd, "-entrybuilder", "-1d", r"\empty", *output, success=False)
    run(cwd, *cmd, "-flavorize", "-1f", "missing.ini", *output, success=False)
    run(cwd, *cmd, "-uwpbuilder", "-1d", r"\empty", *output, success=False)
    template = cwd / "UWP.ini"
    template.write_bytes(b"[Wrong]\nKey=1\n")
    (cwd / "AppInfo/A.ini").write_bytes(b"[Fixture *]\nPackage=Fixture_123\nLangSecRef=3024\n")
    run(cwd, *cmd, "-uwpbuilder", *output, success=False)
    standard = b"[EntryScaffold: UWP App]\nDetectFileBase=%Package%\nFileKeyBase=%Package%\\TempState|*|REMOVESELF\n"
    template.write_bytes(standard)
    run(cwd, *cmd, "-uwpbuilder", success=False)
    require(template.read_bytes() == standard, "template overwrite")
    source.write_bytes(data.replace(b"Test|", b"Test\\|"))
    err = run(cwd, *cmd, "-entrybuilder", "-1d", r"\inputs", *output, success=False)
    require(b"lint reconciliation failed" in err and target.read_bytes() == b"old output",
            "failed reconciliation published output")
    require(len(list(target.parent.glob("*.prelint.txt"))) == 1 and list(target.parent.glob("*.ini")) == [target],
            "diagnostic may enter a later merge")
    run(cwd, *cmd, "-uwpbuilder", *output)
    require(b"[Fixture *]" in target.read_bytes(), "valid generation failed")
    print("Generator input, template, cancel and failed reconciliation protection passed")


def cli_cases(root, tool):
    cwd = root / "cases"
    cwd.mkdir()
    cmd = [tool, "-s", "-offline"]
    original = b"; preserve this comment\r\n[Options]\r\nZ=1\r\nA=2\r\n"
    settings = cwd / "ccleaner.ini"
    settings.write_bytes(original)
    run(cwd, *cmd, "-AutoUpdate", "-ccdebug", "-noprune")
    run(cwd, *cmd, "-ccdebug", "-noprune", "-2f", "missing.ini", success=False)
    saved = cwd / "ccleaner-debugged.ini"
    require(settings.read_bytes() == original and b"[Options]" in saved.read_bytes(), "CC default")
    expected = saved.read_bytes()
    require(expected != original and b"A=2" in expected and b"Z=1" in expected, "CC output fixture")
    saved.write_bytes(original)
    before = original
    run(cwd, *cmd, "-ccdebug", "-noprune", "-2f", saved.name, success=False)
    require(saved.read_bytes() == before, "implicit overwrite")
    for flag in ("-3d", "-3f"):
        run(cwd, *cmd, "-ccdebug", "-noprune", "-2f", saved.name, flag, success=False)
        require(saved.read_bytes() == before, "missing output value authorized overwrite")
    for args in (("-1f", "-3f"), ("-1d", "-3f"), ("-3f", "-nosave"),
                 ("-1f", "-nosave", "-3f", saved.name), ("-3f", "-offline", saved.name),
                 ("-3f", saved.name, "-3f", "other.ini")):
        run(cwd, *cmd, "-ccdebug", "-noprune", "-2f", saved.name, *args, success=False)
        require(saved.read_bytes() == before, "option used as a filename")
    run(cwd, *cmd, "-ccdebug", "-noprune", "-2f", saved.name, "-3f", saved.name)
    require(saved.read_bytes() == expected, "explicit in-place CC debug did not save the expected output")
    blocked = cwd / "blocked.ini"
    blocked.mkdir()
    run(cwd, *cmd, "-ccdebug", "-noprune", "-3f", blocked.name, success=False)
    require(settings.read_bytes() == original, "failed save changed input")
    source = cwd / "duplicate.ini"
    source.write_text("[Sample *]\nSection=One\n[sample *]\nSection=Two\n", encoding="utf-8")
    original = source.read_bytes()
    run(cwd, *cmd, "-debug", "-c", "-1f", source.name, "-3f", source.name, success=False)
    require(source.read_bytes() == original, "duplicate sections overwritten")
    inputs = cwd / "Inputs"
    inputs.mkdir()
    (inputs / "valid.ini").write_text("[First]\nKey=1\n", encoding="utf-8")
    (inputs / "invalid.ini").write_bytes(original)
    run(cwd, *cmd, "-combine", "-strict", "-1d", r"\Inputs", "-3f", saved.name, success=False)
    require(saved.read_bytes() == expected, "strict combine failure changed previous output")
    run(cwd, *cmd, "-browserbuilder", "-1d", r"\Inputs", "-2f", saved.name, success=False)
    require(saved.read_bytes() == expected, "browser validation failure changed previous output")
    ambiguous = cwd / "pattern.ini"
    ambiguous.write_text("[Sample *]\nSection=Test\nDetectFile=%UserProfile%\\Documents\n"
                         "FileKey1=%UserProfile%\\Documents|*REMOVESELF\n", encoding="utf-8")
    run(cwd, *cmd, "-debug", "-opti", "-c", "-1f", ambiguous.name, "-3f", ambiguous.name)
    result = ambiguous.read_text(encoding="utf-8-sig")
    require(r"Documents|*REMOVESELF" in result and "|*|REMOVESELF" not in result, "recursive expansion")
    print("CLI preservation, offline flag consumption, pattern safety and error codes passed")


def junction_cases(root, tool):
    cwd = root / "aliases"
    folder = cwd / "inputs"
    folder.mkdir(parents=True)
    alias = cwd / "alias"
    run(cwd, "pwsh", "-NoProfile", "-Command",
        "New-Item -ItemType Junction -Path './alias' -Target (Get-Item -LiteralPath './inputs').FullName")
    require(alias.samefile(folder), "junction unavailable")
    cmd = [tool, "-s", "-offline"]
    settings = folder / "ccleaner-debugged.ini"
    settings.write_bytes(b"; preserve comments\n[Options]\nZ=1\nA=2\n")
    rules = folder / "A.ini"
    rules.write_bytes(b"[A *]\nLangSecRef=3024\nDetectFile=%Temp%\nFileKey1=%Temp%\\Test|*.tmp\n")
    before = settings.read_bytes(), rules.read_bytes()
    run(cwd, *cmd, "-ccdebug", "-noprune", "-2d", folder, "-2f", settings.name, "-3d", alias, success=False)
    run(cwd, *cmd, "-cc7patcher", "-nodownload", "-1d", folder, "-1f", rules.name, "-2d", folder,
        "-2f", settings.name, "-3d", alias, "-3f", rules.name, success=False)
    for mode in ([], ["-split"]):
        run(cwd, *cmd, "-entrybuilder", *mode, "-1d", folder, "-2d", alias, "-2f", rules.name, success=False)
    require(before == (settings.read_bytes(), rules.read_bytes()), "input changed through a junction")
    for name in ("chromium.ini", "gecko.ini"):
        shutil.copy2(REPO / "Assembler/BrowserBuilder" / name, folder / name)
    browser = [*cmd, "-browserbuilder", "-1d", folder, "-2d", alias, "-2f"]
    files = {p.name: p.read_bytes() for p in folder.iterdir()}
    for name in ("chromium.ini", "browser_additions.ini"):
        run(cwd, *browser, name, success=False)
    require(files == {p.name: p.read_bytes() for p in folder.iterdir()}, "aliased browser input changed")
    run(cwd, *browser, "separate.ini")
    require((folder / "separate.ini").stat().st_size > 0, "distinct output through junction rejected")


def build_cases(root, tool):
    stage = root / "Assembler"
    stage.mkdir()
    for name in CATALOGS:
        shutil.copytree(REPO / "Assembler" / name, stage / name)
    script = "build winapp2.ps1"
    shutil.copy2(REPO / "Assembler" / script, stage / script)
    for f in SENTINELS:
        path = stage / f
        path.parent.mkdir(parents=True, exist_ok=True)
        path.write_bytes(("do not modify: " + f).encode())
    cmd = ["pwsh", "-NoProfile", "-File", script, "-ToolPath", tool]
    run(stage, *cmd, "-GenerateTo", r"\Parity\Existing", success=False)
    run(stage, *cmd, "-GenerateTo", r"\..\Sibling", success=False)
    legacy = stage / "winapp2ool.exe"
    legacy.write_bytes(b"synthetic incompatible executable")
    default = ["pwsh", "-NoProfile", "-File", script]
    refused = run(stage, *default, "-ToolPath", legacy, success=False)
    require(b"Incompatible tool" in refused, "an old binary was accepted")
    run(stage, *cmd, "-LegacyComparison", success=False)
    run(stage, *cmd, "-GenerateTo", r"\Parity\Comparison", "-LegacyComparison")
    fallback = root / "winapp2ool/bin/Release/winapp2ool.exe"
    fallback.parent.mkdir(parents=True)
    shutil.copy2(tool, fallback)
    output = run(stage, *default)
    require(b"Skipping incompatible generator" in output, "default build ignored a stale binary silently")
    run(stage, *cmd, "-Verify")
    require(len(list((stage / "Entries").rglob("*.ini"))) == 29, "missing buckets")
    inspect_rules(root)
    (stage / "Entries/F.ini").write_text("[Changed]\nKey=1\n", encoding="utf-8")
    run(stage, *cmd, "-Verify", success=False)
    for f in SENTINELS:
        require((stage / f).read_bytes() == ("do not modify: " + f).encode(), f)
    print("Build, drift detection and all sentinels passed")


if __name__ == "__main__":
    parser = argparse.ArgumentParser()
    parser.add_argument("--tool", type=Path, required=True)
    tool = parser.parse_args().tool.resolve(strict=True)
    root = Path(tempfile.mkdtemp(prefix="winapp2-safety-"))
    print("Test evidence", root, flush=True)
    network_cases(root, tool)
    cc7_and_browser_cases(root, tool)
    flavor_cases(root, tool)
    generator_cases(root, tool)
    cli_cases(root, tool)
    junction_cases(root, tool)
    build_cases(root, tool)
