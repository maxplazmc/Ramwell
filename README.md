# Ramwell Free for Windows 11

[Download the installer](https://ramwell.freebuff.site/) · [Get the source ZIP](https://github.com/maxplazmc/Ramwell/archive/refs/heads/main.zip) · [Try the demo](https://ramwell.freebuff.site/#overview) · [Browse the source](src/)

Ramwell shows which apps are using your memory and helps you decide whether to free any of it. Its local RAM advisor checks background activity on your PC. Smart clean can trim memory while your apps stay open.

## Scan and manage processes

Choose **Smart scan** to see processes using at least 15 MB. In **Settings** (Ctrl+,), set a different minimum or choose 0 to see every process. Scan results include protected tasks. Only eligible background tasks can be trimmed by Smart clean.

Select a row in **Overview** to see its actions. **Close app** requests a normal exit. For a helper you may be offered **Close main app**. Save your work before using **End task**, which immediately stops the selected process. Windows shell actions are limited to closing a folder window.

## Set a temporary limit

Select a process in Overview and choose **Limit RAM**, or open **Apps → Limit RAM**. Drag the slider, use the arrow keys, or choose the plus and minus buttons to adjust by 64 MiB. Review the process list and choose **Apply limit**. Dragging alone changes nothing. Use **Edit limit → Remove limit** to undo it.

Save your work first. The selected app can crash or lose unsaved work if Windows refuses a memory allocation. This cap covers committed memory shared by the selected process and the verified helpers included at the time of applying it. New processes and unrelated instances stay outside it. The RAM column measures resident memory and can show a different value. This control does not immediately free RAM.

Verified background tasks can also be limited. A protected process requires separate confirmation for a single-process cap and stays protected from cleanup. Windows components, unverified processes and some sandboxed apps cannot be limited. Closing the main process, protecting it or quitting Ramwell normally clears the cap. Windows retains process grouping until the processes exit. If Ramwell is forcibly stopped, restart the affected app and its helpers to clear remaining restrictions.

This repository contains **Ramwell Free 2.6.0 for Windows x64** and **Ramwell CMD 2.4.1**. It includes the C# and WPF source, interface artwork, build script, and tests. The website may offer a different installer version. Ramwell Premium and the macOS preview are separate projects.

**Personal use only.** You can read the source and build and run it privately for personal, noncommercial use. Commercial use and redistribution require separate permission. See the [Ramwell Free license](LICENSE) for details, including GitHub forks.

## Install Ramwell CMD with one command

On **Windows 11 x64**, open **Command Prompt** (search for `cmd` in Start). Paste this whole line and press Enter. You can run it from any folder without administrator access.

```bat
curl.exe -q -fsS https://raw.githubusercontent.com/maxplazmc/Ramwell/0769b2039feec12c58726ff777111a4bc5b7f1ea/install.cmd -o "%TEMP%\Ramwell-CMD-Setup.cmd" && "%TEMP%\Ramwell-CMD-Setup.cmd"
```

**Prefer a double-click?** Open [install.cmd](https://github.com/maxplazmc/Ramwell/blob/0769b2039feec12c58726ff777111a4bc5b7f1ea/install.cmd), click **Download raw file**, then double-click the saved file. No PowerShell variables are needed.

**Already installed?** Close other Ramwell CMD sessions. On 2.4.0 or newer, run `ramwell update` in Command Prompt or `update` inside Ramwell. Type `UPDATE` when prompted. On 2.3.0, exit all sessions and use the installer above once. Type `version` to check for `2.4.1`.

The assistant opens after installation. At `ramwell >`, try `top 5` or `watch`. Type `exit` to leave. Next time, open a **new Command Prompt** and type **`ramwell`**. For a single report, run `ramwell status`.

The [installer](https://github.com/maxplazmc/Ramwell/blob/0769b2039feec12c58726ff777111a4bc5b7f1ea/install.cmd) downloads a [specific Free source revision](https://github.com/maxplazmc/Ramwell/tree/f02143dad64db82fc63875600033f307f3a35aea) and Microsoft WebView2 from NuGet, checks their SHA-256 hashes and builds the console locally. It adds `%LOCALAPPDATA%\Programs\Ramwell CMD` to your user PATH. It leaves the desktop app alone and runs only when you open it.

- **If Windows cannot find the command**, close all Windows Terminal windows and reopen Command Prompt. You can also run `"%LOCALAPPDATA%\Programs\Ramwell CMD\ramwell.exe"` directly.
- **To reinstall**, exit Ramwell CMD and run the line above again.
- **To uninstall**, exit the assistant, open a new Command Prompt, type `ramwell-uninstall` and confirm with **Y**. Your desktop settings stay in place.

## Start from the ZIP

1. On Windows 11 x64, select **Code → Download ZIP**, then right-click the downloaded ZIP and choose **Extract All**.
2. Open the extracted folder containing `src` and the two launchers.
3. Double-click **Build and Run.cmd** for the desktop app or **Ramwell CMD.cmd** for the terminal assistant.

The launchers find their own folder and compile the selected app. The first build needs Internet access to download Microsoft WebView2 from NuGet. No PowerShell commands or administrator access are required. After building, you can open `bin\App\Ramwell.exe` or `bin\Terminal\Ramwell-CMD.exe` directly. Close a running copy before rebuilding it.

## Ramwell in Command Prompt

Run `ramwell` after installing or open **Ramwell CMD.cmd** from the extracted ZIP. At the `ramwell >` prompt, try **What uses the most RAM?**, **What does Chrome do?** and **Should I close it?**

| Request | What you get |
| --- | --- |
| `status` or `top 5` | System RAM or the five largest app groups. Shared pages may be counted more than once. |
| `specs` | Windows version, processor, graphics, RAM modules, motherboard, firmware and storage. |
| `apps` or `tasks` | List closable app windows or all processes, sorted by memory. |
| `close` or `close chr` | Choose an app by number or filter by name. You can also use `close chrome` or `close 1234` for an exact name or PID. |
| `end` or `end 1234` | Review one eligible background process. Type `END` to stop just that process immediately. |
| `trusted` or `not trusted` | Running processes with your desktop trust labels. |
| `find chrome` or `explain 1234` | Matching tasks or a local explanation of one process ID. |
| `watch` | A live meter and a walking companion. Press any key to return. |
| `protected` | Running processes on the desktop app's protected list. |
| `suggestions` | Up to ten background tasks the local memory advisor considers quiet. |
| `smart clean` or `clean 1234` | Review eligible tasks together or by PID. Type `TRIM` exactly to confirm. Any other response cancels. |
| `version` or `check-update` | Show this CMD version or check GitHub for a signed release. |
| `update` | Check for a newer CMD release. Type `UPDATE` if you want to install it. |
| `clear` | Clear the console while keeping your session. |
| `help` or `exit` | List commands or stop the assistant. |

The assistant recognizes memory-related phrases locally. It uses Ramwell's activity model, runs no shell commands from your input, and sends no questions online. It samples while the prompt is open. Give it at least 45 quiet seconds to learn. Only eligible background tasks using at least 64 MiB can be suggested. A trim can briefly slow down an app as memory reloads. Smart clean keeps apps open.

**Closing an app** — Save your work first. Type `close`, pick a number, then type `Y` to ask the app to quit. If it stays open or leaves verified helpers running, check for save prompts and review the list. Type `END` to stop the listed processes immediately, or press Enter to leave them running. Forced exits can lose unsaved work.

**Ending one background process** — Type `end` and choose a number or filter by name. Use `N` and `B` to change pages. Outside the menu a number is a PID. The single-process menu skips protected, system and unverified tasks. Cleanup protection still allows a separate manual app close. The app review checks for helpers in the app folder using their parent chain. Independent copies and unrelated services may stay open.

CMD only contacts GitHub when you ask for an update check. It verifies a signed version and installer hash before launching setup. Setup downloads the pinned source and WebView2 package and installs CMD in your user profile. A ZIP build stays in its original folder.

From an existing Command Prompt, run `"Ramwell CMD.cmd"` inside the extracted folder. After building, you can also run `bin\Terminal\Ramwell-CMD.exe top 5` for a single report. Command-line arguments cannot approve a trim. Redirected input cannot confirm closing, cleanup or installation.

## Find out what's using your RAM

1. Download **Ramwell-Setup.exe** from the [Ramwell website](https://ramwell.freebuff.site/) and run the installer on Windows 11.
2. Open **Overview** and sort by **Most RAM**. Search by app name or process ID to find a specific task.
3. Click the largest group below the memory gauge to see its processes. For a list of windows you can close, choose **Apps → Open apps**. Use **Details** to pick a process if several windows match.
4. Click the shield beside an app you want Ramwell to leave alone, like a game or a video editor.
5. Check **RAM advisor** for suggestions. If your PC feels slow and available memory stays low, review the suggested tasks before using **Smart clean**.

## What does this process do?

Double-click a process name in the Free desktop app. Ramwell shows its local description, current memory use and advice about closing it. Choose **AI Overview** to look up the process by name. If Google has no matching overview, Ramwell can show a labeled catalog or Wikipedia result.

- **Get a Google AI Overview for each process I open** is optional. It works for familiar, unfamiliar and protected apps. Enabling it only checks the process whose details you open. Turn it on here even if you used the older unfamiliar-process setting.
- **Remember Google overviews on this PC** saves successful Google answers with their dates. Reopening the same program at the same path works offline, even after a restart or a change of process ID.
- **Refresh overview** checks again. If the search fails, your previous answer stays available. **Clear saved** removes all Free reviews for your Windows account. Turning off remembering pauses use of the saved answers and keeps them on disk.

Reviews are encrypted for your Windows account. They have no automatic expiration. The file is limited to 2 MiB. If a review cannot be saved, Ramwell tells you. The current advice and protection status are evaluated separately each time.

## Common questions

**Should I clean RAM whenever usage looks high?**

Usually you can skip it if your apps feel responsive. Windows uses spare memory for caching. Apps may load trimmed data back into memory when they need it again.

**Will Smart clean close my game?**

Smart clean leaves apps running. **Close app** is a separate action that asks for confirmation. You can review your exclusions in [Protected](https://ramwell.freebuff.site/#protected).

**Will this improve FPS?**

That depends on what is slowing down your game. Freeing memory may help when memory is scarce. It won't fix a GPU bottleneck or guarantee higher frame rates.

**What gets sent online?**

The advisor runs locally. A new online search can send the process name to Google, winget.run and Wikipedia. **Search by product** uses the displayed product name when you choose it. File paths and process IDs stay on your PC. Viewing a saved answer makes no online request. A matching name cannot verify the file. The update checker contacts the selected source when you request a check.

## Optional PowerShell build

In File Explorer, open the extracted folder containing `build.ps1`, right-click empty space and choose **Open in Terminal**. In a PowerShell session that allows local scripts, run the commands below. If your computer restricts PowerShell scripts, use the double-click launchers above. The build uses the .NET Framework 4.x compiler and WPF assemblies included with Windows 11.

```powershell
.\build.ps1
.\bin\App\Ramwell.exe
```

For the console, run `.\build.ps1 -Target Terminal` followed by `.\bin\Terminal\Ramwell-CMD.exe`. Both builds verify the SHA-256 of [Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50). For offline builds, pass `-WebViewPackage` with the path to that exact package. The desktop app's browser-based lookup needs the Microsoft Edge WebView2 Runtime.

Keep the executable and its neighboring DLLs together. Running a local build shares preferences with the installed Free edition under `%LOCALAPPDATA%\Ramwell`. Building alone neither installs the app nor modifies those preferences.

## Run the tests

```powershell
.\build.ps1 -Target Test
.\build.ps1 -Target TerminalTest
.\build.ps1 -Target UITest
```

The first two commands check the advisor, prompt, and cleanup safeguards using simulated activity. The last requires an interactive Windows desktop. It tests saved overviews in an isolated folder, the tutorial, process list, chart controls, themes, and a disposable window it opens and closes. Set `$env:RAMWELL_TEST_GOOGLE='fixtures'` before the UI test to also check the overview reader with simulated pages. Use `'1'` to include a live search for ShareX. UI tests can save screenshots and process information under `bin\UITest`. Review those files before sharing them.

## Distribution

The [official download page](https://ramwell.freebuff.site/) hosts the desktop installer. The desktop updater uses a public key to verify releases. Private signing material and release tooling are excluded. Ramwell CMD has its own installer above.

Microsoft's WebView2 components have their own license and notices, copied alongside the executable as `LICENSE.txt` and `NOTICE.txt`.
