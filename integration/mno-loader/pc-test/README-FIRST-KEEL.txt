MODERN NAVAL OPERATIONS - MNO ON R.A.T.S. KEEL - PC TEST
For Sea Power 0.9.3 Build 261123 public beta (Seapower-Scripts.dll ea653e49) with R16 installed.
This is a test on your own PC. It uploads nothing. Do not run Upload-PC.cmd.

WHY
MNO is moving off SEST's own Anchor Chain loader (the R16 "fork") onto R.A.T.S. Keel.
MNO's checks and adapters now live in a normal mod, MNO Loader, that Keel runs before
it starts any mod. Keel needs a small change for that (the "preparer hook"). It is not
in a Keel release yet, so this test builds Keel from its public source with that change,
on your PC, for your PC only. The pack holds no Keel file: it holds the change (a patch
file) and the scripts that download Keel's source from GitHub and build it here.
Keel's licence allows you to build and run your own build on your own computer. Do not
share the build.

WHAT CHANGES ON YOUR PC (all undone by step 8)
- %LOCALAPPDATA%\MNO-Keel-Test: Keel's source and build, the backups and the receipts.
- Sea Power_Data\StreamingAssets gets three folders: SeaPowerKeel-MNO-Test (the Keel test
  build, version 0.8.900, with the method history from Keel's Workshop folder), MNO-Loader,
  and MNO-SEST-Keel (the Keel build of SEST Runtime Fixes, SEST UI Follow-up and SEST
  Identify Data Paths in its plugins folder, with a copy of the SEST pack's
  sest_runtime.ini, laid out like the SEST pack).
- KeelSetup.exe (from Keel's Workshop folder, you click Install) adds Keel's stub to
  BepInEx\plugins and its patcher to BepInEx\patchers, and renames Anchor Chain's
  preloader to AnchorChain.Preloader.dll.keel-off.
- The R16 SEST loader is switched off: BepInEx\config\SEST-BetaAnchorChain\enable.flag is
  renamed to enable.flag.disabled, as R16's own Repair does. Its files stay.
- usersettings.ini: the three folders go to the top of the mod list, switched on.
- BepInEx\config\dev.sewerlabs.seapowerkeel.cfg (Keel's settings): one entry that trusts
  this exact MNO.Preparer.dll. If the file was not there before, step 8 deletes it.
- Desktop\MNO-Keel-Notes.txt: your notes for the play session.
Step 2 copies every file it will change to a backup folder first.

WHAT IT NEVER TOUCHES
- Steam Workshop items: nothing in steamapps\workshop changes, not the SEST pack, not Keel,
  not Anchor Chain, not any author's mod.
- Authors' files, the game's own files (Sea Power_Data\Managed and the rest), your saves,
  the Steam beta branch.

HOW TO RUN A STEP
Open Windows PowerShell (Start menu, type PowerShell, press Enter). Copy one block, paste it
into the window, press Enter. Each step ends with a line in green capitals when it worked,
then "Press any key to continue". If a step stops, it says why in red and changes nothing
it has not recorded; copy the text and send it, do not work around it.
Close Sea Power before every step.
The steps assume the game is in C:\Program Files (x86)\Steam\steamapps\common\Sea Power,
as the R16 toolkit does. If it is somewhere else:
 - add -GameRoot "your Sea Power folder" after the .cmd name in steps 3, 4, 6 and 8;
 - change the $g line at the top of the blocks in steps 2 and 10 (and in the checklist);
 - in step 9 run R16's Repair with -GameRoot as you did for R16 SETUP.
If step 4 is cut off (window closed, PC restarted), run step 8 before you run step 4 again;
step 8 then also undoes what Keel Setup did. If step 3 or step 8 is cut off, run it again.


STEP 1. EXTRACT THE PACK
Save MNO-Keel-PC-Test.zip in your Downloads folder, then run:

    $zip = "$HOME\Downloads\MNO-Keel-PC-Test.zip"
    (Get-FileHash -LiteralPath $zip -Algorithm SHA256).Hash.ToLower()
    Expand-Archive -LiteralPath $zip -DestinationPath "$HOME\Downloads" -Force
    Get-ChildItem -LiteralPath "$HOME\Downloads\MNO-Keel-PC-Test" -Recurse | Unblock-File
    Get-ChildItem -LiteralPath "$HOME\Downloads\MNO-Keel-PC-Test" | Select-Object Name

Success: the long number it prints is the SHA-256 given with the ZIP, and the list shows
1-Build-Keel.cmd, 2-Install-MNO-on-Keel.cmd, 3-Collect-Keel-Results.cmd, 4-Restore-R16.cmd,
PLAYTEST-CHECKLIST-KEEL.txt and README-FIRST-KEEL.txt.


STEP 2. CHECK THE TOOLS AND THE GAME
    $g = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Sea Power"
    git --version
    dotnet --list-sdks
    (Get-FileHash -LiteralPath "$g\Sea Power_Data\Managed\Seapower-Scripts.dll").Hash.Substring(0, 8).ToLower()

Success: "git version 2..." on the first line; a line that starts with 8.0.423 or a later
8.0.4xx (for example 8.0.425); and ea653e49 on the last line.
If git is missing, run:      winget install --id Git.Git -e --source winget
If no 8.0.4xx SDK is listed: winget install --id Microsoft.DotNet.SDK.8 -e --source winget
After an install, close PowerShell, open a new one and run this step again.
If the last line is not ea653e49, stop: the game is not on Build 261123.


STEP 3. BUILD KEEL (5 to 15 minutes; needs the internet: GitHub and nuget.org)
    Set-Location "$HOME\Downloads\MNO-Keel-PC-Test"
    .\1-Build-Keel.cmd

It downloads Keel's source at commit 9bcb35e, applies the MNO preparer hook patch, checks
that the result is exactly the reviewed source, builds it, and puts the build into
StreamingAssets\SeaPowerKeel-MNO-Test (switched off until step 4).
Success: "Patched source tree ... matches the reviewed tree." in green, a table of SHA-256
hashes, then "KEEL TEST BUILD READY: SeaPowerKeel 0.8.900 ...". Copy the hash table into
your notes later (step 5 creates the notes file).


STEP 4. INSTALL MNO ON KEEL
    Set-Location "$HOME\Downloads\MNO-Keel-PC-Test"
    .\2-Install-MNO-on-Keel.cmd

It backs up first, then opens Keel Setup. In the Keel Setup window: check the folder box
shows your Sea Power folder, click Install, wait for the text that starts with "Done.",
click Close. The script then carries on by itself.
Success: green lines for each change, "Keel trusts MNO Loader: [Loading] TrustedPreparers =
io.github.sest-hobby.mno-loader=..." and "MNO ON KEEL INSTALLED".
If it says Keel Setup was closed without installing, run this step again and click Install.
Do not run R16 SETUP or Repair-PC.cmd from now until step 8: they would switch the R16
loader back on.


STEP 5. PLAY THE TEST
    notepad (Join-Path ([Environment]::GetFolderPath('Desktop')) 'MNO-Keel-Notes.txt')
    notepad "$HOME\Downloads\MNO-Keel-PC-Test\PLAYTEST-CHECKLIST-KEEL.txt"

Work through checks K1 to K20 in the checklist and write pass, fail or not tried, with what
you saw, in the notes file. Save the notes file before step 6.


STEP 6. COLLECT THE RESULTS
Quit Sea Power first.
    Set-Location "$HOME\Downloads\MNO-Keel-PC-Test"
    .\3-Collect-Keel-Results.cmd

Success: "RESULTS COLLECTED: ...\Desktop\MNO-Keel-Results-<date>.zip" and a list of the
files it took. Upload that one ZIP file. It holds the BepInEx and Keel logs, Player.log,
the two receipts, file lists with hashes, the mod list and your notes; nothing else.


STEP 7. (ONLY IF ASKED) PLAY AGAIN
You can play more and run step 6 again; each run makes a new ZIP.


STEP 8. RESTORE R16
Quit Sea Power first.
    Set-Location "$HOME\Downloads\MNO-Keel-PC-Test"
    .\4-Restore-R16.cmd

It opens Keel Setup again: click Restore, wait for "Everything Keel's setup changed is back
as it was.", click Close. Then it deletes the three test folders (each file only when it is
still the one the test put there), takes the three rows out of the mod list, switches every
other mod back on or off as it was before step 4 (Keel's crash window can switch a pack off),
takes the MNO entry out of Keel's settings (or deletes that file if step 4 made it), and
renames enable.flag.disabled back to enable.flag.
If it says Keel's crash window (KeelWatcher) is still open, close that window and run this
step again.
Success: "RESTORE DONE." in green. If it lists lines under "Look at these before you go on",
copy them into your notes.


STEP 9. LET R16 CHECK ITSELF (R16 REPAIR)
    $r = @(Get-ChildItem -LiteralPath "$HOME\Downloads" -Recurse -Depth 3 -Filter Repair-PC.cmd -ErrorAction SilentlyContinue | Where-Object { Test-Path -LiteralPath (Join-Path $_.DirectoryName 'R16\Repair-SEST-Beta-Startup.ps1') } | Sort-Object LastWriteTime -Descending)
    $r | ForEach-Object { $_.FullName }
    if ($r.Count -gt 0) { & $r[0].FullName } else { Write-Host 'R16 toolkit not found in Downloads: double-click Repair-PC.cmd in your R16 toolkit folder.' }

Success: the first line is your R16 toolkit folder's Repair-PC.cmd, and Repair ends with
"Reviewed beta code installed: R16-..." in green. If it stops, keep the message and send it.


STEP 10. START CHECK OF R16
Start Sea Power to the main menu, wait ten seconds, quit. Then run:

    $g = "${env:ProgramFiles(x86)}\Steam\steamapps\common\Sea Power"
    Select-String -LiteralPath "$g\BepInEx\LogOutput.log" -Pattern 'verified \(ea653e49\)', 'BETA SAFE BOOTSTRAP READY', 'ADAPTED DynamicCampaignMod', 'Keel' | ForEach-Object { $_.Line }

Success, as in R16's README-FIRST start check: "Sea Power 0.9.3-261123 verified (ea653e49)",
"BETA SAFE BOOTSTRAP READY; enable=True ..." and "ADAPTED DynamicCampaignMod ...
side-colour=8, terrain-background=1". No line about Keel's preloader patcher.
If enable=False, run step 9 again. Your PC is then back on R16 as before the test.

Left on purpose after step 8: %LOCALAPPDATA%\MNO-Keel-Test (source, backups, receipts;
delete it when you no longer need it), BepInEx\cache\Keel-prepared and BepInEx\Keel-*.txt
(Keel's own files; nothing reads them without Keel).
