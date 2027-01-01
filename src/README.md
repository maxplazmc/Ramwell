# Ramwell Free source guide

The [build script](../build.ps1) compiles the Windows desktop app. Start with [Memory.cs](Memory.cs) for the entry point and [App.xaml](App.xaml) for the main window.

| Area | Files |
| --- | --- |
| Monitoring and advice | Memory.cs, Intelligence.cs, Session.cs |
| Process descriptions | About.cs, Identification.cs, AppLookup.cs, ProcessDialog.cs |
| Protection and closing apps | Trust.cs, Close.cs, Memory.cs |
| Charts, appearance and tutorial | Graph.cs, Themes.cs, Modes.cs, Tutorial.cs |
| Seasonal scenes and artwork | Ambient.cs, Art.cs, Worlds.cs, PNG and ICO resources |
| Manual updates | Updates.cs, Updates.xaml, WebUpdates.cs, release-public.xml |
| Tests | Verify.cs, InterfaceTests.cs |

The XAML and images are embedded resources. The build keeps their resource names stable so the app can load them at runtime.
