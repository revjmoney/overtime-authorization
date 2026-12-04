<h1 align="center">Overtime Authorization</h1>

<p align="center"><b>Your PC is authorized to stay late. Doris has stamped the slip.</b><br>
Program No. 8 from the <a href="https://github.com/revjmoney/office-of-useless-software">Office of Useless Software</a>.</p>

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

<p align="center">By Rev. J. Money · <a href="https://jmscnc.com">jmscnc.com</a></p>

## Notice from Internal Affairs

> **Case 8-OT.** A report has been received that this department is **useful**. Policy 5 of the Office states that every program issued here is useless and that reports of utility will be investigated. The investigation is ongoing. Until it is complete, the department continues to operate under protest. Doris has been asked to stamp everything twice.

## What it does

One click on the clock in the tray keeps your PC awake through a long render, an AI job or a big download. No sleep, and if you like, no screen-off. Overtime ends when the time runs out, when the program you picked closes, or when you click again.

| Service | Detail |
|---|---|
| Clock in | **Left-click** the tray clock. It turns amber and says OT. Doris stamps **Form 8-OT**: AUTHORIZED, PENDING INVESTIGATION. Left-click again to clock out. |
| For a while | **Right-click** for 1, 2, 4 or 8 hours, or until you clock out. A left-click repeats your last choice. |
| Until a program closes | **Right-click, Clock in until a program closes...** and pick it from the list. Python, Node, Java and ffmpeg jobs are listed even without a window, with the script they are running (for example `ComfyUI\main.py`), so three `python.exe` rows can be told apart. Add "and at most" a number of hours as a safety stop: whichever comes first. |
| Keep the screen on | A tick in the menu. Off: the PC stays awake but the screen may turn off. On: the screen stays on too. |
| Sleep when done | A tick in the menu. When the time runs out or the program closes, Doris turns off the lights: a 60 second countdown, then the PC sleeps. Move the mouse, press a key or click the slip to cancel. Clocking out yourself never sleeps the PC. |
| Extend by 1 hour | While on overtime with a time limit. Reluctantly stamped. Overtime with no limit is never given one. |
| Hours logged | Every slip files your hours. The total is kept on file for the investigation. |
| Demonstration | `OvertimeAuthorization.exe /demo` shows the slips and a 10 second countdown that does not sleep. |

## Install

64-bit Windows 10 or 11, with .NET Framework 4.5 or later, which they include. Nothing to download. Build it with the compiler Windows already has:

```powershell
powershell -ExecutionPolicy Bypass -File .\Build.ps1
```

Then run `OvertimeAuthorization.exe`. It waits in the tray, off duty, until you click it.

## What it really does to your PC

*This section is not a joke.*

- **Power:** while on overtime it asks Windows to stay awake with `SetThreadExecutionState` (system required, plus display required if you ticked **Keep the screen on**). When overtime ends, or the program closes or crashes, the request is gone and your normal power settings apply again. **No power plan, power setting, registry value or screensaver setting is ever changed.**
- **Limits of that request:** closing a laptop lid, pressing the power button or choosing Sleep from the Start menu still sleeps the PC. Microsoft documents that this request does not stop a screensaver; with **Keep the screen on** the screen stays on, but a screensaver may still start. Windows' idle timer keeps counting during overtime, so once overtime ends, a PC that has been idle a long time may go to sleep soon afterward. That is your normal power plan at work.
- **Sleep when done** (only if you tick it): at the end of a timed or program-watched overtime, it wakes the screen once so the countdown can be seen, then after 60 seconds asks Windows to sleep (`SetSuspendState`, sleep, never hibernate or shut down). Your power plan may still turn that sleep into hibernation (hybrid sleep or "hibernate after"). If the PC already slept on its own while the job finished, it does not sleep the PC again on waking.
- **Reading other programs:** only while the program list is open, it reads the names and window titles of running programs and, for Python, Node, Java and ffmpeg, their command lines (through WMI, on your PC only), to show you which script each one runs. None of this is saved or sent anywhere. While watching a program it holds a handle that can only wait for that program to exit; it cannot read or change the program.
- **Windows it shows:** small slips in the bottom-right corner. They never take the keyboard or focus; a click dismisses them.
- **Exit:** **Ctrl+Alt+Q** quits, and so does **Leave the office** in the tray menu. Ctrl+Alt+Q is shared with the other programs from the Office of Useless Software: one press closes all of them. If you are on overtime, the PC may sleep again afterward, and a last slip says so. If a different program has taken the shortcut, Overtime Authorization refuses to start.
- **Quiet hours:** Honors the Department of Quiet Hours (see the catalog's quiet protocol), as `OvertimeAuthorization`. While quiet, overtime still ends on time, but without a slip or sound; the sleep countdown still appears, silently, so the PC never sleeps without one.
- **No network, no telemetry, no autostart, no installer, no admin rights.**
- **Saved data:** `%LOCALAPPDATA%\OvertimeAuthorization\settings.txt` holds your last time choice, the three ticks, the slip number and the total minutes logged. Nothing about which programs you watched.
- **Removal:** quit it, run `OvertimeAuthorization.exe /forget` to delete that folder, then delete the program.

## Status

**Pre-release.** The automated tests pass off-screen with a simulated PC (fake power, processes and clock). The real power request, process watching and the program list were checked on a real PC (`Test.ps1 /real`, which never sleeps the PC). The sleep itself has not been tried on a real PC yet.

```powershell
powershell -ExecutionPolicy Bypass -File .\Test.ps1
```

## Support

Overtime is not free. Coffee is.

<p align="center">
  <a href="https://buymeacoffee.com/revjmoney"><img src="docs/img/buy-me-a-coffee.svg" width="300" alt="Buy me a coffee"></a>
</p>

For products that do something on purpose, visit **[jmscnc.com](https://jmscnc.com)**.

## License

[GPL-3.0](LICENSE). Copyright © 2026 Rev. J. Money, [jmscnc.com](https://jmscnc.com).
