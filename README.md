# Poptart's Popups

I built Poptart's Popups because Google Docs, Sheets and Slides kept coming back to the Windows **right-click → New** menu every time I rebooted. You can hide any combination of the three, and Poptart can reapply your choices after you sign in.

It grew from there. Now you can also tidy up **Send To** and hide selected Windows and third-party commands in File Explorer. You can restore your choices from the same tabs.

> **After a reboot**
> On my PC, Google Docs, Sheets and Slides **will reappear** in the New menu after every reboot. With **Run once after sign-in** enabled, Poptart waits **60 seconds after sign-in** by default to give Google Drive time to start, then hides the entries you selected. You can change the delay on the **New menu** tab. Clicking **Apply changes** takes effect immediately.

**[Download the Windows installer](https://github.com/MadMeower/PoptartsPopups/releases/latest/download/Poptarts-Popups-Setup.exe)** · [Release notes](https://github.com/MadMeower/PoptartsPopups/releases/latest) · [MIT license](LICENSE)

![Poptart's Popups showing Google Docs, Sheets and Slides hidden in the New menu](preview.png)

## Meet Poptart

Poptart is my cat, a silver-grey Maine Coon. He works security in my book *Echoes of Paradise*. Here, he guards the New menu. And yes, he really does look that annoyed.

## Support the project

Every feature is free. If you would like to support development, choose Donate in the app for a QR code or visit [paypal.me/DonutMeow](https://paypal.me/DonutMeow). Donations are optional.

## Installation

Run Poptarts-Popups-Setup.exe on Windows 10 or 11 with .NET Framework 4.8. This is an unsigned preview. It installs for your account in %LOCALAPPDATA%\Programs\PopTart. Open Poptart's Popups from Start to change your settings.

Close earlier versions before running setup and accept the upgrade prompt to keep your settings. The internal folder, executable, registry keys and task retain the PopTart name for compatibility.

## Apply your choices

1. Click **Apply changes** on each tab you edit before switching tabs. It saves that tab only. AI actions opens Windows Settings, where changes take effect directly.
2. After applying all your choices, wait for file transfers to finish and click **Restart Explorer** once. Confirm only when ready. Folder windows may close and the taskbar will briefly disappear. Poptart reapplies your saved New menu choices immediately after Explorer restarts and checks again five seconds later. Wait for confirmation before reopening the menu. Restarting does not save pending edits.
3. Reopen the right-click menu to check the results. If a change still does not appear, save your work and sign out and back in.

## Apps

Hide Google Drive commands, Send with Tailscale or the Spybot submenu for your Windows account. Drive uses a shared menu handler, so sharing, copying links, opening in Drive, Gemini and offline access commands may disappear together. PopTart does not edit Google registrations. The Windows Share controls are separate. Restore all on Apps affects only these three choices.

## Windows

Check the commands to hide, then select Apply changes. Uncheck a command to bring it back or use Restore all to reset this tab. The modern Windows 11 menu and toolbar can differ from the classic menu.

- Share (classic menu) keeps your existing Share choice.
- Share with (Windows 11 submenu) targets the separate ModernShareFlyout command. This experimental setting starts unchecked. After applying it and restarting Explorer, right-click a file. Windows may still show the submenu or toolbar button. Neither Share option changes network permissions or repairs the Share dialog.
- Scan with Microsoft Defender targets the right-click scan shortcut for files, folders and drives. Poptart's Popups does not change antivirus settings or exclusions. Manual scans remain available in Windows Security.
- Restore previous versions may also hide the Previous Versions tab in Properties. Restore this option to use that tab again. No backups are deleted.
- Add to Favorites targets the file command. Existing favorites are preserved.
- Pin to Start targets both Explorer pin handlers, which can also affect Unpin from Start in Explorer. Existing pins stay in place.

Poptart's Popups uses per-user shell extension blocks and a ProgrammaticAccessOnly value on the file favorite verb. It skips existing overrides and only removes its own matching values on restore or uninstall. Some entries vary by Windows build.

## AI actions

Open Actions settings takes you to Settings > Apps > Actions on supported Windows 11 builds. Turning off all listed apps disables their commands. Explorer may still display AI actions with "No actions available". Poptart's Popups cannot independently remove that empty submenu. The switches affect Windows recommendations beyond Explorer. If the page is unavailable or the menu remains, your Windows version may not support hiding it this way. Poptart's Popups does not change these switches. Re-enable the apps in Settings to restore actions, even after uninstalling Poptart's Popups.

## Open with

Select Hide the Microsoft Store suggestion and Apply changes to hide the Store lookup in the Windows app picker for unfamiliar file types. This does not disable the Store or remove every Store link in Explorer. Microsoft documents this policy for Pro, Enterprise, Education and IoT Enterprise. Windows Home may ignore it.

Poptart's Popups sets the current user's NoUseStoreOpenWith value under Software\Policies\Microsoft\Windows\Explorer only when no existing user or machine value is detected. Restore default or uninstall removes the value created by Poptart's Popups if it still equals 1. No sign-in task is required. Tests used an isolated key, not the live picker.

## Send To

Check destinations to hide and click Apply changes. Uncheck individual items and apply to bring them back, or choose Restore all on this tab. Changes only affect this tab. Switching tabs discards unapplied Send To selections.

Poptart's Popups moves supported files from your Send To folder to %LOCALAPPDATA%\Programs\PopTart\Hidden SendTo and restores them on uninstall. Supported types include .lnk, .ZFSendToTarget, .DeskLink, .mydocs and .MAPIMail. Other files and folders are left alone. No sign-in task is needed for this feature. If a matching name appears in both folders, rename one copy before restoring. Poptart's Popups will not overwrite it.

## New menu

Poptart's Popups scans the Explorer cache and readable app package manifests for your account. Refresh rescans and discards pending choices. Explorer may show a different list in some locations. Folder and other non-extension entries are protected. App-managed entries such as Paint and Notepad templates are read-only. Hidden means Poptart's Popups removed the entry. Off menu means the entry is absent from the cache but registered by Google or saved in preferences. Unchecking an absent entry stops future filtering. Only entries removed by Poptart's Popups can be restored directly.

Check the items to hide. To hide only Docs, check Google Docs and leave Sheets and Slides clear. Apply changes updates the current user's Explorer New menu cache immediately. Reopen the menu to check it.

**Apply changes works immediately.** The default 60-second delay applies only at sign-in to give Google Drive time to start.

If Run once after sign-in is selected and any items are checked, a Task Scheduler logon task runs PopTart --clean once after the chosen delay. It runs as your user and exits. If another app rebuilds the list later, reapply or try a longer delay.

Restore entries turns off the task and restores only entries Poptart's Popups removed. Removing Poptart's Popups via Settings > Apps also restores those entries. Backup and preferences are kept under HKCU\Software\PopTart. No Google registration keys or registry permissions are changed.

If you previously set up a separate cleanup task, it will still hide all three items at sign-in. Disable it before relying on individual choices, then sign out and back in to let Explorer rebuild the list. Poptart's Popups cannot restore items removed by another tool.

After a fresh Windows sign-in, the default task removed Google Docs, Sheets and Slides at the one-minute mark on the test PC. Timing may vary with Google Drive startup.

## Build from source

On 64-bit Windows with .NET Framework 4.8, open PowerShell in the project folder and run the following command.

```powershell
.\build.ps1
```

The script uses the .NET Framework C# compiler and produces `Poptarts-Popups-Setup.exe` with the app embedded. Only this setup file is needed for installation. The donation QR image is included. The optional DonationQr.java utility uses ZXing and is not required to build the app.

To run the test suite from the project folder, use `Start-Process .\Test.exe -ArgumentList '--test' -Wait`. The tests create temporary registry entries, a test installation and a scheduled task under your account. Explorer restarts are simulated. Check `passed.txt` or `failure.txt` for results.
