Optional performance modules

Some builds include experimental workers for combat, contacts and the interface. Skip this guide if the corresponding DLLs are absent.

Steps

1. Open AC Pack Settings > Performance. Look for Combat workers, Contact and sensor workers or UI workers.
2. Change one option and restart. Compare the same mission before and after.
3. If the option causes problems, switch it off and restart.

Optional session controls

Under %USERPROFILE%\AppData\LocalLow\Triassic Games\Sea Power\Mods, open CombatWorker, ParallelRangeProbe or UiWorkerProbe. Write on, off or status to live\mode.request and read live\status.txt. Session changes expire on restart.

CombatWorker uses settings.ini. Workers accepts 1–12, MaxPairsPerPhase 4–256 and MaxWaitPerFrameMs 0–10. Restart after editing. Keep the existing defaults unless testing a specific change.
