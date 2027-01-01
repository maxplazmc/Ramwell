# Ramwell Free for Windows 11

[Download the installer](https://ramwell.freebuff.site/) · [Get the source ZIP](https://github.com/maxplazmc/Ramwell/archive/refs/heads/main.zip) · [Try the demo](https://ramwell.freebuff.site/#overview) · [Browse the source](src/)

Ramwell shows which apps are using your memory and helps you decide whether to free any of it. Its local RAM advisor checks background activity on your PC. Smart clean can trim memory while your apps stay open.

This repository contains the **2.4.0 Windows x64 Free edition**. It includes the C# and WPF source, interface artwork, build script, and tests. The website may offer a different installer version. Ramwell Premium and the macOS preview are separate projects.

**Personal use only.** You can read the source and build and run it privately for personal, noncommercial use. Commercial use and redistribution require separate permission. See the [Ramwell Free license](LICENSE) for details, including GitHub forks.

## Install Ramwell CMD with one command

On **Windows 11 x64**, open **Command Prompt** (search for `cmd` in Start). Paste this whole line and press Enter. You can run it from any folder without administrator access.

```bat
curl.exe -q -fsS https://raw.githubusercontent.com/maxplazmc/Ramwell/47c2d869489d9ed5a6c2cc0bdc264b12bb5d9410/install.cmd -o "%TEMP%\Ramwell-CMD-Setup.cmd" && "%TEMP%\Ramwell-CMD-Setup.cmd"
```

**Upgrading from 2.3.0?** Exit every Ramwell CMD session, run the line above once in Command Prompt, then type `version` in the assistant. It should say `2.4.0`. For future releases, run `ramwell update` in Command Prompt or `update` inside Ramwell.

The assistant opens after installation. At `ramwell >`, try `top 5` or `watch`. Type `exit` to leave. Next time, open a **new Command Prompt** and type **`ramwell`**. For a single report, run `ramwell status`.

The [installer](https://github.com/maxplazmc/Ramwell/blob/47c2d869489d9ed5a6c2cc0bdc264b12bb5d9410/install.cmd) downloads a [specific Free source revision](https://github.com/maxplazmc/Ramwell/tree/8493e63910c256bb140924b2309e325303808aa5) and Microsoft WebView2 from NuGet, checks their SHA-256 hashes and builds the console locally. It adds `%LOCALAPPDATA%\Programs\Ramwell CMD` to your user PATH. It leaves the desktop app alone and runs only when you open it.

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
| `close 1234` or `close chrome` | Check the exact window and type `CLOSE 1234` using the PID shown to confirm. Press Enter to cancel. |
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

Only `close` sends a normal Windows close request. Save your work first. The app can ask you to save, minimize to the tray or stay open. For multiple matches, use the window PID from `apps`. System tasks, unverified windows and background helpers are excluded. Cleanup protection allows a separate manual close.

CMD only contacts GitHub when you ask for an update check. It verifies a signed version and installer hash before launching setup. Setup downloads the pinned source and WebView2 package and installs CMD in your user profile. A ZIP build stays in its original folder.

From an existing Command Prompt, run `"Ramwell CMD.cmd"` inside the extracted folder. After building, you can also run `bin\Terminal\Ramwell-CMD.exe top 5` for a single report. Command-line arguments cannot approve a trim. Redirected input cannot confirm closing, cleanup or installation.

## Find out what's using your RAM

1. Download **Ramwell-Setup.exe** from the [Ramwell website](https://ramwell.freebuff.site/) and run the installer on Windows 11.
2. Open **Overview** and sort by **Most RAM**. Search by app name or process ID to find a specific task.
3. Click the largest group below the memory gauge to see its processes. For a list of windows you can close, choose **Apps → Open apps**. Use **Details** to pick a process if several windows match.
4. Click the shield beside an app you want Ramwell to leave alone, like a game or a video editor.
5. Check **RAM advisor** for suggestions. If your PC feels slow and available memory stays low, review the suggested tasks before using **Smart clean**.

## Common questions

**Should I clean RAM whenever usage looks high?**

Usually you can skip it if your apps feel responsive. Windows uses spare memory for caching. Apps may load trimmed data back into memory when they need it again.

**Will Smart clean close my game?**

Smart clean leaves apps running. **Close app** is a separate action that asks for confirmation. You can review your exclusions in [Protected](https://ramwell.freebuff.site/#protected).

**Will this improve FPS?**

That depends on what is slowing down your game. Freeing memory may help when memory is scarce. It won't fix a GPU bottleneck or guarantee higher frame rates.

**What gets sent online?**

The advisor runs locally. Double-click a process to see its description. If you choose online lookup or enable automatic lookup for unfamiliar processes, Ramwell can send the process name to Google, winget.run and Wikipedia. A matching name cannot verify the file. The update checker contacts the selected source when you request a check.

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

The first two commands check the advisor, prompt, and cleanup safeguards using simulated activity. The last requires an interactive Windows desktop. It tests the tutorial, process list, chart controls, themes, and a disposable window it opens and closes. UI tests can save screenshots and process information under `bin\UITest`. Review those files before sharing them.

## Distribution

The [official download page](https://ramwell.freebuff.site/) hosts the desktop installer. The desktop updater uses a public key to verify releases. Private signing material and release tooling are excluded. Ramwell CMD has its own installer above.

Microsoft's WebView2 components have their own license and notices, copied alongside the executable as `LICENSE.txt` and `NOTICE.txt`.
