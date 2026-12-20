# MNO 1.2 • display, performance and DCM add-on review

20 December 2026 • Windows • test material only

Keep the current campaign and installed runtime unchanged for the first comparison. No files here install a runtime or edit a save. The two DCM extensions are optional. The test profiles are independent of the performance changes.

## 1. Check the second display

Use a stable tactical scene. Pause for colour comparisons. Take the same view with identical camera, weather, altitude, time of day and zoom on the primary display, then the detached 3D view. Capture both screenshots before touching Bright Night Mode. Record whether it is daylight, dusk or night. Compare the files side by side on one display. If the mismatch follows the captured view, investigate the rendering or capture path. If identical files only look different on different monitors, compare monitor presets and Windows HDR and colour profiles. In a night scene only, repeat with Bright Night Mode toggled, then restore it. Avoid a global gamma adjustment on this evidence.

The supplied GlobalEye image is dark blue with very little shadow detail. Earlier captures show WorldViewMonitor=1, BrightNightMode=False, 2560x1440, VSync=2 and a 120 target. These values are historical. The game routes the world camera. MNO adds a compass overlay with a depth clear and an empty scene mask. High Altitude Sky Fix also reported volumetric clouds on the main camera. The screenshot alone cannot identify which stage produced the colour. No graphics settings or third-party code were modified.

## 2. Measure one battle

Keep the game in focus, at 1x and unpaused. Use the same tactical save, camera and zoom. Avoid busy transitions and note local start and end times for each segment. Allow a 30-second warm-up and at least 90 seconds per state, with no menu or focus changes. If time is limited, do B, C and D.

| Segment | World view | Sensor Views |
|---|---|---|
| A | Primary | Windows closed |
| B | Second display | Windows closed before opening any |
| C | Second display | Open the same overlays that caused the slowdown and note their names |
| D | Second display | Close them again |

Use B versus C for the open-window cost and B versus D for work that might persist after closing. A versus B isolates the detached view. Repeat the same interval from the same tactical save where practical. A different battle, changed simulation speed or more units can invalidate the comparison. Closing the panels may still leave a plugin loaded. A separate full restart with Sensor Views disabled in a temporary profile is a follow-up only if B and D differ. Retain the original MNO profile.

After the run and before the next game launch, open PowerShell in the extracted folder and run

    .\MNO-View-Check.ps1

If the game is in a custom library and detection fails, specify -GameRoot and -WorkshopRoot with paths to Sea Power and steamapps\workshop\content\1286220 respectively. Attach the new MNO-View-*.txt and the times of each segment. The script reads Player.log, selected settings and Keel entries and hashes files. It writes a new text report only. It has no upload or settings-edit step. Review the report before sharing. It also works with the current published runtime. Game timestamps in the frame samples are UTC. Keel file timestamps are reported separately. The display sample line is new in the source candidate only. Logged plugin activity alone cannot establish which panels were on screen.

## 3. DCM tests after the display comparison

Use the published loader and a disposable new world for each profile. Keep your established campaign on the profile used to create it. Back up usersettings.ini and your saves first. The extra profiles are for the captured beta 261216b. Check the report for changed or unreviewed inputs. Missing optional files are fine when testing without that item. Recheck a changed item before loading it into a test save.

With the game closed, append the three sections from MNO-DCM-Tests.ini to the end of usersettings.ini in %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power. Replace matching profile sections if already present. Keep one copy of each. Select the chosen test in Mod Manager > Mod Profiles, Accept and Restart. Keep the standard order and leave Pacific and unrelated extras off. Restore the MNO 1.2 profile and restart before returning to the existing campaign.

| Order | Profile | Check |
|---|---|---|
| 1 | Standard MNO 1.2 | Time to usable GCO map, map FPS and clicks at fixed zoom, balance, save size and reload |
| 2 | DCM Ground | Ground orders, map counters, one budget deduction, persistence and battle return |
| 3 | DCM Construction | Note initial installations even with generation options off. Check one build, queue, balance, map changes, save and reload |
| 4 | DCM Both | Only after isolated tests pass. Repeat both orders, check for duplicated costs, lost orders, sluggish clicks and battle return |

Record map FPS manually. MNO's tactical frame reports do not cover every strategic screen. Use the same start, faction, zoom, speed and timing interval across cases. Record whether a mission followed departure from port or just advancing time. Keep any failing generated mission and its log. The earlier combined run also had Pacific active. That run recorded 2,412 installations and a 4,076,212-character building payload. Neither figure establishes a frame-rate penalty. Construction and Expanded Ground Forces started successfully then, which does not establish save compatibility.

## 4. Engineering evidence

The separate 19 December Player(1).log had 96 frame reports. For 90 windows lasting 29 to 31 seconds and focused at report time, the median of reported average FPS was 10.4. Of 37,281 frames, 15,648 exceeded 50 ms. RigHost.Update ran three times per frame in these windows. This shared timing includes multiple R.A.T.S. features. No individual overlay state was captured. The median simulation sample per frame was 94 ms in sub-10 FPS windows versus 2.47 ms in windows above 20 FPS. Per-window calculation uses call count times mean duration divided by frame count. Timings are nested. Do not add them. Mission changes, pauses and time compression were uncontrolled.

The candidate avoids checking the pop-out resource dictionary and creating the F11 close callback while hidden. It skips constructing the hidden world tab identity and stops enumerating assemblies after the two bridge decisions settle, while preserving independent Contacts retries. It adds one display sample per performance interval with route, camera, colour space and game clock data. It leaves simulation and sensor polling unchanged. Verify F11 open, pop out, close, reopen, switch back from battle and inspect Contacts and Formation after a late load. The measured median SyncWindow cost was only 0.20 ms per frame across the 84 windows where it appeared, so expect limited gains from that change alone.

The previous Keel log identifies DCM's missing AI.ShipAntiShipMissileAutoEngagementBlocked check. The existing CampaignSalvo test explains why the old rename was retired. Keep that independent from the aircraft-loading error. No other remembered warning is established by this line.

No full release or live gameplay verification. Combined reference set uses the captured 261216b game image and earlier pinned Unity, BepInEx and Anchor Chain references. The candidate needs a current full capture and PC validation before integration. Keep the original Workshop versions and saves intact.
