# Poptart's Popups

I built Poptart's Popups to hide just three items. Google Docs, Sheets and Slides kept coming back to the Windows **right-click → New** menu every time I rebooted. You can hide one, two or all three. Poptart updates the menu list directly, avoiding the desktop icon flashing that some other fixes cause.

Since then, Poptart has taken on the rest of the right-click menu, too. You can hide selected Windows and third-party commands, trim **Send To**, open File Explorer to a favorite folder, manage startup apps and use **Poptart Patrol** to watch for changes.

> **After a reboot**
> On my PC, Google Docs, Sheets and Slides **will reappear** in the New menu after every reboot. With **Run once after sign-in** enabled, Poptart waits **60 seconds after sign-in** by default to give Google Drive time to start, then hides the entries you selected. You can change the delay on the **New menu** page. Clicking **Apply changes** takes effect immediately.

**[Download the Windows installer](https://github.com/MadMeower/PoptartsPopups/releases/latest/download/Poptarts-Popups-Setup.exe)** · [Release notes](https://github.com/MadMeower/PoptartsPopups/releases/latest) · [MIT license](LICENSE)

## Overview

Use the sidebar or search to find a setting. A dot beside a page marks pending edits. Overview refreshes when you return to it or switch back to the app. The cards count hidden New and Send To entries and blocked menu groups, tracked Explorer customizations, disabled startup apps, and automatic New menu repairs recorded today. One repair can hide multiple items. Clearing the local activity log resets the repair count.

![Overview with example data](overview-preview.png)

![Poptart's Popups showing Google Docs, Sheets and Slides hidden in the New menu](preview.png)

## Meet Poptart

Poptart is my cat, a silver-gray Maine Coon. He works security in my book *Echoes of Paradise*. Here, he guards the New menu. And yes, he really does look that annoyed.

## Support the project

Every feature is free. If you would like to support development, choose Donate in the app for a QR code or visit [paypal.me/DonutMeow](https://paypal.me/DonutMeow). Donations are optional.

## Installation

Run Poptarts-Popups-Setup.exe on Windows 10 or 11 with .NET Framework 4.8. The official 0.16.1 release includes a digitally signed, timestamped installer and app. To update from 0.16.0, close the main window, run the new installer and accept the upgrade prompt. Your saved choices are kept. It installs for your account in %LOCALAPPDATA%\Programs\PopTart. Open Poptart's Popups from Start to change your settings.

Close earlier versions before running setup and accept the upgrade prompt to keep your settings. The internal folder, executable, registry keys and task retain the PopTart name for compatibility.

## Apply your choices

1. Switch pages freely, then click **Apply changes** once for all pending menu and Explorer edits. Startup manager, Cleanup, Patrol and one-time actions have their own controls. Restore buttons affect their own section immediately after confirmation. AI actions opens Windows Settings, where changes take effect directly.
2. After applying all your choices, wait for file transfers to finish and click **Restart Explorer** once. Confirm only when ready. Folder windows may close and the taskbar will briefly disappear. Poptart reapplies your saved New menu choices immediately after Explorer restarts and checks again five seconds later. Wait for confirmation before reopening the menu. Restarting does not save pending edits.
3. Reopen the right-click menu to check the results. If a change still does not appear, save your work and sign out and back in.

## Recommended Cleanup

Click **Cleanup** under System. **Select recommended** previews up to six changes for the current account. It selects hiding Widgets, setup reminders, the welcome screen after updates, Windows tips, Start promotions and lock screen trivia. It skips settings that are already in place. Review **Pending changes**, clear anything you want to keep and choose **Apply changes**. **Discard selections** cancels pending edits. Restart Explorer from the main window when finished. Some preferences need a sign-out and sign-in.

The category list also includes these optional changes.

- **Taskbar** includes left alignment, Task View, Search visibility or icon only, separate buttons, seconds, flashing, badges and End task. Using End task can discard unsaved work.
- **Explorer** includes supported sidebar pins, drive letter order, Recycle Bin confirmation and Copy to folder or Move to folder on the classic menu. Sidebar changes are experimental. They leave files and cloud syncing alone. Duplicate removable drive entries are outside this per-user cleanup.
- **Input and windows** includes the five-Shift shortcut, mouse acceleration, shaking to minimize, Snap suggestions on hover and the Snap bar.
- **Everyday** includes clipboard history, Num Lock at sign-in, restarting apps and classic Alt+Tab where supported. Clipboard history can retain sensitive text. Num Lock depends on hardware and startup behavior.

Uncheck a managed change and apply to undo it. **Restore my previous settings** restores only Cleanup changes, across all categories. Uninstall also restores these changes. Poptart records the original values under its own user settings and leaves later edits made outside the app alone. A successful save verifies the stored preference. Windows versions, policies and hardware can affect visible results. Cleanup adds no background process.

## Explorer

The File Explorer section has three pages. **Apply changes** saves all three together. **Restore all Explorer settings** restores all three, including removal of your custom shortcut if it still matches the copy Poptart created.

### Start folder

1. Check **Add “Explorer - My Folder” to Start**. Browse to an existing folder or enter its full path. Choose **Test folder** to open it without saving.
2. Optionally check **Also use for Win+E**. Apply your changes, then search Start for **Explorer - My Folder**. You can pin this shortcut. Poptart leaves your existing pinned shortcuts alone.
3. Restart Explorer when you finish editing. The experimental Win+E option sets a per-user Explorer OpenNewWindow command to open your chosen folder directly in Windows Explorer. Windows may ignore the override or use it for other Explorer launches. Existing user overrides are left alone. Clear the Win+E checkbox and apply to go back. A network folder requires the drive or share to be available. Clearing the shortcut checkbox and applying removes both options.

**This PC** controls regular Explorer launches separately. **Stop automatic folder type detection** sets the per-user folder template to General items for new views, so Windows is less likely to switch to Music or Pictures columns based on folder contents. Existing views and explicit folder customizations can still take precedence. Poptart never deletes your folder layout history.

### View and Navigation

Choose file extensions, hidden files, compact spacing on Windows 11, selection checkboxes, the full title-bar path, thumbnails and empty drives. Protected operating system files keep their separate setting. Some versions of Explorer limit where the full path is displayed.

You can also expand the sidebar to follow the open folder, reopen folder windows at sign-in, hide sync provider notifications and hide recent files or frequent folders from Home. Hiding these items does not clear history. Reopening windows uses Explorer’s own setting without adding a Poptart task.

The **classic right-click menu** option is experimental on Windows 11. Existing per-user overrides are left alone. Windows may ignore it. Restart Explorer to check. **Restore all Explorer settings** and uninstall restore saved settings that still match what Poptart applied, preserving later changes made elsewhere.

**Show Downloads as one list** hides group headings like Today and Yesterday without moving any files. It applies immediately to the open Downloads view. If Poptart opens Downloads, click the button again once the folder loads. Use a separate Downloads window if needed. Click **Restore grouping** before closing Poptart to undo the change, or use Explorer’s **Group by** menu afterward. This is a one-time change that leaves other folders alone.

## Apps

Hide Google Drive commands, Send with Tailscale, the Spybot submenu, Open in Terminal, Edit with Notepad or Edit with Paint for your Windows account. Availability depends on installed apps and the Windows build. Drive uses a shared menu handler, so sharing, copying links, opening in Drive, Gemini and offline access commands may disappear together. PopTart does not edit Google registrations. The Windows Share controls are separate. Restore all on Apps affects only this tab.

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

**Manage Open with history** lets you pick a file extension and check apps to remove from its recent list. Apply inside the dialog. This does not change the default app or uninstall anything. Registered apps can still appear. To undo, choose **Restore this type**. Restore before editing the same type again. If Windows has changed the list, Poptart preserves the newer history. Uninstall restores any unchanged lists.

Select Hide the Microsoft Store suggestion and Apply changes to hide the Store lookup in the Windows app picker for unfamiliar file types. This does not disable the Store or remove every Store link in Explorer. Microsoft documents this policy for Pro, Enterprise, Education and IoT Enterprise. Windows Home may ignore it.

Poptart's Popups sets the current user's NoUseStoreOpenWith value under Software\Policies\Microsoft\Windows\Explorer only when no existing user or machine value is detected. Restore default or uninstall removes the value created by Poptart's Popups if it still equals 1. No sign-in task is required. Tests used an isolated key, not the live picker.

## Send To

**Add folder** creates a shortcut immediately in your Send To folder. Existing shortcuts are never overwritten. Shortcuts you add stay after uninstall. To remove one, restore it if hidden, open `shell:sendto` in Explorer, and delete only that shortcut.

Check destinations to hide and click Apply changes. Uncheck individual items and apply to bring them back, or choose Restore all on this tab. Your edits stay pending when you switch pages.

Poptart's Popups moves supported files from your Send To folder to %LOCALAPPDATA%\Programs\PopTart\Hidden SendTo and restores them on uninstall. Supported types include .lnk, .ZFSendToTarget, .DeskLink, .mydocs and .MAPIMail. Other files and folders are left alone. No sign-in task is needed for this feature. If a matching name appears in both folders, rename one copy before restoring. Poptart's Popups will not overwrite it.

## New menu

Poptart's Popups scans the Explorer cache and readable app package manifests for your account. Refresh asks before discarding pending New menu choices. Explorer may show a different list in some locations. Folder and other non-extension entries are protected. App-managed entries such as Paint and Notepad templates are read-only. Hidden means Poptart's Popups removed the entry. Off menu means the entry is absent from the cache but registered by Google or saved in preferences. Unchecking an absent entry stops future filtering. Only entries removed by Poptart's Popups can be restored directly.

Check the items to hide. To hide only Docs, check Google Docs and leave Sheets and Slides clear. Apply changes updates the current user's Explorer New menu cache immediately. Reopen the menu to check it.

**Apply changes works immediately.** The default 60-second delay applies only at sign-in to give Google Drive time to start.

If **Run once after sign-in** is selected and any items are checked, a Task Scheduler logon task runs PopTart --clean once after the chosen delay. It runs as your user and exits. Explorer can rebuild the New menu hours later. With sign-in cleanup enabled, opening Poptart also reapplies your saved choices immediately.

For automatic repairs during the day, choose **Patrol → Standing guard → Save mode**. While running, this optional mode checks the New menu when it starts and responds to Windows registry notifications, including rebuilds after the sign-in task has finished. It can repair a change before the scheduled delay ends. It does not poll, lock the menu or edit Google Drive registrations. Sleeping and On patrol leave no ongoing watcher. Clearing **Run once after sign-in** and applying stops automatic New menu repairs.

Restore entries turns off the task and restores only entries Poptart's Popups removed. Removing Poptart's Popups via Settings > Apps also restores those entries. Backup and preferences are kept under HKCU\Software\PopTart. No Google registration keys or registry permissions are changed.

If you previously set up a separate cleanup task, it will still hide all three items at sign-in. Disable it before relying on individual choices, then sign out and back in to let Explorer rebuild the list. Poptart's Popups cannot restore items removed by another tool.

After a fresh Windows sign-in, the default task removed Google Docs, Sheets and Slides at the one-minute mark on the test PC. Timing may vary with Google Drive startup.

## Poptart Patrol

Open **Poptart Patrol** under System. **Check now** takes a snapshot without enabling background checks. Choose a mode and click **Save mode**. The first check establishes a baseline. On patrol is preselected, and no Patrol task is created until you save a background mode.

- **Sleeping** checks when you launch Poptart. No Patrol task runs.
- **On patrol** also checks once about ten seconds after sign-in and exits.
- **Standing guard** starts immediately and at sign-in. A separate instance of the installed app waits for registry and file notifications without polling. Switch back to Sleeping and save to stop it.

While **Standing guard** is active, Poptart’s cat shield stays in the Windows notification area even with alerts off. Look under the arrow beside the clock if Windows puts it in the overflow. Double-click it to open Poptart, or right-click for Patrol settings, Startup Manager and **Exit guard until next sign-in**. To restart it sooner, save Standing guard again in Patrol. To keep it off at future sign-ins, save Sleeping or On patrol. Closing the main Poptart window leaves the guard running.

Background notifications are optional. Click **Check now** to refresh an open window. **Recent changes** keeps the last 100 detected additions, changes and removals. Times indicate when Poptart noticed a change. A one-time check can miss temporary changes. The local snapshot stores names and fingerprints under HKCU\Software\PopTart. Uninstall removes this data and the separate Patrol task. The Google cleanup delay is independent.

Patrol watches the current user and shared Startup folders and common Windows Run keys, including the 32-bit machine key on 64-bit Windows. It checks file size and modification time for startup files. It can miss a newly created Run key until the next scan. The watcher does not track changes to enabled status, scheduled tasks, services or context menus.

### Activity log

Right-click Poptart’s tray icon and choose **Activity log**, or open **Patrol → Activity log**. Search by name or filter by category. Choose **Refresh** to see events recorded since you opened the window.

The newest 500 events stay on this PC under the current user's Poptart settings. They include startup changes Patrol detects, enable and disable actions in Startup Manager, changes and restores made through Cleanup, Explorer and menu controls, guard activity and repair failures. When hidden New menu items reappear, look for **Reappeared** followed by **Automatically hid**. The second entry means the app verified the write. If notifications are enabled, Standing guard can also show one alert for the batch.

Times are local detection times. Poptart cannot identify the program responsible, monitor every Windows setting or guarantee that no events were missed. Anyone with access to this account can change its history. Earlier startup events are labeled **Earlier**. **Clear log** removes all categories and Recent changes after confirmation. It keeps your settings and startup baseline. There is no upload of log entries.

### Manage startup

Choose **Patrol → Manage startup** or double-click an item in **Startup entries**. You can use the manager without turning on background checks. Select an entry to see its source and, when available, the local program path, icon and company name from the file. The company name is self-reported. Right-click to open the file location. For a Startup shortcut, this selects the shortcut itself.

For personal Run and Startup folder entries marked **Edit**, check to enable or uncheck to disable. Review **Pending changes** and click **Apply changes**. This changes Windows startup approval for the next sign-in. It leaves the program, its launch command and any running instance alone. **Discard** cancels unsaved selections. To reverse an applied change, toggle the entry again and apply. These choices stay in Windows after uninstalling Poptart.

**Default on** means no explicit Windows approval record was found. Shared entries, unrecognized statuses, one-time and policy registrations and scheduled tasks are view-only. **Windows Startup Apps** opens the Windows controls for additional options.

**Marked hidden** shows Startup files with the hidden attribute and sign-in or boot tasks marked hidden in Task Scheduler. Many ordinary Windows tasks have that flag. Other entries absent from Startup Apps may appear under **Scheduled tasks** or **RunOnce and policies**. The task list is scanned on demand. An enabled task may have conditions or apply to another account. This view does not cover every way software can start, such as services, drivers or every packaged app.

## Build from source

On 64-bit Windows with .NET Framework 4.8, open PowerShell in the project folder and run the following command.

```powershell
.\build.ps1
```

Local builds skip signing by default. To sign a release, pass `-ReleaseSigner` with the absolute path to a PowerShell signing script that accepts `-File`. The build checks the timestamped app signature before embedding the app, then signs and checks the installer. Test binaries skip signing.

The script uses the .NET Framework C# compiler and produces `Poptarts-Popups-Setup.exe` with the app embedded. Only this setup file is needed for installation. The donation QR image is included. The optional DonationQr.java utility uses ZXing and is not required to build the app.

To run the test suite from the project folder, use `Start-Process .\Test.exe -ArgumentList '--test' -Wait`. The tests create temporary registry entries, a test installation and a scheduled task under your account. Explorer restarts are simulated. Check `passed.txt` or `failure.txt` for results.
