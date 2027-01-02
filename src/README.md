# Ramwell Free source guide

The [shared build script](../Build%20and%20Run.cmd) compiles the desktop and console apps. Start with [Memory.cs](Memory.cs) for the desktop entry point, [App.xaml](App.xaml) for its main window, and [Terminal.cs](Terminal.cs) for the console assistant.

| Area | Files |
| --- | --- |
| Monitoring and advice | Memory.cs, Intelligence.cs, Session.cs |
| Process descriptions | About.cs, Identification.cs, AppLookup.cs, ProcessDialog.cs, OverviewStore.cs |
| Protection and closing apps | Trust.cs, Close.cs, Memory.cs, Limits.cs, LimitWindow.xaml |
| Charts, appearance and tutorial | Graph.cs, Themes.cs, Modes.cs, Tutorial.cs |
| Seasonal scenes and artwork | Ambient.cs, Art.cs, Worlds.cs, PNG and ICO resources |
| Manual updates | Updates.cs, Updates.xaml, WebUpdates.cs, release-public.xml |
| Tests | Verify.cs, TerminalTests.cs, InterfaceTests.cs |

The XAML and images are embedded resources. The build keeps their resource names stable so the app can load them at runtime.
