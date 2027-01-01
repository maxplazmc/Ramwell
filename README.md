# Ramwell Free for Windows 11

[Download Ramwell for free](https://ramwell.freebuff.site/) · [Try the interactive demo](https://ramwell.freebuff.site/#overview) · [Browse the source](src/)

Ramwell shows which apps are using your memory and helps you decide whether to free any of it. Its local RAM advisor checks background activity on your PC. Smart clean can trim memory while your apps stay open.

This repository contains the **2.3.0 Windows x64 Free edition**. It includes the C# and WPF source, interface artwork, build script, and tests. The website may offer a different installer version. Ramwell Premium and the macOS preview are separate projects.

**Personal use only.** You can read the source and build and run it privately for personal, noncommercial use. Commercial use and redistribution require separate permission. See the [Ramwell Free license](LICENSE) for details, including GitHub forks.

## Find out what's using your RAM

1. Download **Ramwell-Setup.exe** from the [Ramwell website](https://ramwell.freebuff.site/) and run the installer on Windows 11.
2. Open **Overview** and sort by **Most RAM**. Search by app name or process ID to find a specific task.
3. Click the shield beside an app you want Ramwell to leave alone, like a game or a video editor.
4. Check **RAM advisor** for suggestions. If your PC feels slow and available memory stays low, review the suggested tasks before using **Smart clean**.

## Common questions

**Should I clean RAM whenever usage looks high?**

Usually you can skip it if your apps feel responsive. Windows uses spare memory for caching. Apps may load trimmed data back into memory when they need it again.

**Will Smart clean close my game?**

Smart clean leaves apps running. **Close app** is a separate action that asks for confirmation. You can review your exclusions in [Protected](https://ramwell.freebuff.site/#protected).

**Will this improve FPS?**

That depends on what is slowing down your game. Freeing memory may help when memory is scarce. It won't fix a GPU bottleneck or guarantee higher frame rates.

**What gets sent online?**

The advisor runs locally. Double-click a process to see its description. If you choose online lookup or enable automatic lookup for unfamiliar processes, Ramwell can send the process name to Google, winget.run and Wikipedia. A matching name cannot verify the file. The update checker contacts the selected source when you request a check.

## Build from source

On Windows 11 x64, download and extract the repository or clone it with Git. Open PowerShell in the folder containing `build.ps1`. Use a PowerShell session that allows local scripts. The build uses the .NET Framework 4.x compiler and WPF assemblies included with Windows 11.

```powershell
.\build.ps1
.\bin\App\Ramwell.exe
```

The first build downloads [Microsoft.Web.WebView2 1.0.4402.50](https://www.nuget.org/packages/Microsoft.Web.WebView2/1.0.4402.50) from NuGet and checks the package's SHA-256 before extracting the required files. For offline builds, pass `-WebViewPackage` with the path to a copy of that exact package. The browser-based lookup needs the Microsoft Edge WebView2 Runtime.

Keep the executable and its neighboring DLLs together. Running a local build shares preferences with the installed Free edition under `%LOCALAPPDATA%\Ramwell`. Building alone neither installs the app nor modifies those preferences.

## Run the tests

```powershell
.\build.ps1 -Target Test
.\build.ps1 -Target UITest
```

The first command checks the advisor with simulated activity. The second requires an interactive Windows desktop. It tests the tutorial, process list, chart controls, themes, and a disposable window it opens and closes. UI tests can save screenshots and process information under `bin\UITest`. Review those files before sharing them.

## Distribution

The build produces a local executable. The [official download page](https://ramwell.freebuff.site/) hosts the installer. The updater uses a public key to verify releases. Private signing material and release tooling are excluded.

Microsoft's WebView2 components have their own license and notices, copied alongside the executable as `LICENSE.txt` and `NOTICE.txt`.
