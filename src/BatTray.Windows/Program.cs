using System.Runtime.InteropServices;
using BatTray.Windows;

// One copy only: the Start menu shortcut must not add a second widget next to the one autostart launched.
using var showSettings = new EventWaitHandle(false, EventResetMode.AutoReset, @"Local\BatTray.ShowSettings");
using var single = new Mutex(false, @"Local\BatTray");
// After an update the previous version is still closing, so wait for it.
var patience = args.Contains(LatestRelease.UpdatedArgument) ? TimeSpan.FromSeconds(30) : TimeSpan.Zero;
try
{
    if (!single.WaitOne(patience))
    {
        AllowSetForegroundWindow(-1);   // let the running copy take focus for its panel
        showSettings.Set();
        return;
    }
}
catch (AbandonedMutexException) { }   // the previous copy was killed: the mutex is ours now

ApplicationConfiguration.Initialize();
Application.Run(new TrayContext(showSettings));
single.ReleaseMutex();

[DllImport("user32.dll")] static extern bool AllowSetForegroundWindow(int processId);
