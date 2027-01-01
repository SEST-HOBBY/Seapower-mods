# GCO base access: play test

For MNO 1.2.24. Checked in the cloud on Dynamic Campaign Mod 1.0.7's own code and the game's own
sea map. Seen in the game on 1 January 2027: step 8, and a refused course as in step 3. Start a **new** Career each time: careers already begun are not changed.

| # | Do this | You should see |
|---|---|---|
| 1 | GCO, Career, US, *Barents Sea, north of the Kola Inlet*, begin | First order *Watch the approaches to Ramsund Naval Station*; a message that allied bases are closed and that HQ's own order follows |
| 2 | Right-click the sea with the boat chosen, *Return to port* | Only American ports. Ramsund is not in the list |
| 3 | Draw a course onto Ramsund | The boat stops off the port, with a message why |
| 4 | Carry the order out (18 hours near the point) | *Norway opens Ramsund Naval Station to you*; it is in *Return to port* now; HQ's own order arrives |
| 5 | F11, World Operations overview | A BASE ACCESS block: what is open, who asks next |
| 6 | New Career at *Naval Air Station Sigonella* with a patrol squadron; try to move aircraft to Gioia del Colle | Refused: Italy has not opened it |
| 7 | Carry out *Cover the sea lane near Gioia del Colle Air Base* | The field and its squadrons are yours to command |
| 8 | New Career at *Souda Bay naval base* (listed as a task force) | You have ships off Crete and command Souda Bay; Greece asks you to guard Salamis |
| 9 | Save after step 7 or 8, load | The same bases are open and under your command |
| 10 | Load a Career saved before this update | Every base open, no requests |

To judge by playing: whether the first jobs are too long or too easy, and whether three extra bases are too many to run.

If something goes wrong: `WorldBaseAccess=0` under `[Runtime]` in `plugins/sest_runtime.ini`, and the lines with
*GCO base access* in the log.
