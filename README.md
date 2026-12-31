# ForeverNote

## Setting up on a new computer

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download) and [Docker](https://www.docker.com/products/docker-desktop/).
From the root of the repository:

1. Copy `.env.example` to `.env`, and choose a password for the database in it.
2. Start the database: `docker compose up -d`
3. To bring your notes from another computer, copy a backup to `Presentation/ForeverNote.MVC/App_Data/Backups` and
   [restore it](#backups) now.
4. Start the app: `dotnet run --project Presentation/ForeverNote.MVC`
5. Open http://localhost:5192 and choose your email and password.

The page of step 5 is there as long as `App_Data/Settings.cfg`, which has the connection to the database, doesn't exist.
It only opens on the computer that the app runs on.

## Accounts

The account that you made in step 5 has the role Administrator. It adds other people with a link at Settings,
Invitations. At Settings, Accounts, it can give them roles, and switch accounts off without deleting anything.

- Everyone has notebooks, notes, projects, tasks, alerts, hats and API keys of their own, and only finds their own. The address of
  something of another user gives an error (403), on the pages and in the API.
- What someone can do besides that depends on their roles, at Settings, Roles. Someone can have several, and can do what any of them
  allows. Administrator can do everything, everyone has User, and you can change or delete Support and Inviter and make your own.
- No role lets someone read what others wrote. An administrator also can't choose a new password for someone else, only email them a link.
- Nobody can give a role with more than they can do themselves, or change the account of someone who can do more.
- Two permissions still lead to the notes of everyone for who really wants to: Manage scheduled tasks decides where the backups go,
  and Change the settings controls the email account that sends the links for new passwords. Only give those to people you trust with everything.
- Settings, Access log shows who changed accounts, roles, settings and scheduled tasks. The database refuses to change or delete it.
- The backups have everything of everyone. An export only has what belongs to the user who makes it.
- The files and the database aren't encrypted, so whoever has access to the computer that the app runs on can read all notes.
- Others can make an account themselves when you allow it on the Accounts page: everyone, or everyone after you approve them. New
  apps don't allow it. When email is set up, they first get a link to show that the address is theirs.
- Settings, Invitations makes a link for one person, that works once and for 7 days. The app emails it when it can, and you can send it
  yourself. Who is invited doesn't need approval. Administrators can invite, and who has a role that allows it, like Inviter. To let everyone do
  it, change the role User. Who doesn't manage accounts can invite 10 people a day.
- The links have the address on the Accounts page. As it is started above, the app only listens on this computer. For others it needs
  an address that they can open, with HTTPS.
- Everything from before there were accounts belongs to the account that was there, which became an administrator.

### Deleting an account

Everyone can delete their own account at Settings, Delete my account, with their password. An administrator can delete the account of
someone else on the Accounts page, after switching it off. The only administrator can't delete their own account.

- It deletes everything in the account at once, also the trash, the API keys and the invitations that they sent.
- The access log keeps the email address, because the database refuses to change it. The reports keep the counts of earlier days,
  but they don't show anymore whose those were.
- Backups from before that still have the account, until newer ones replace them. The files go to the folder `Deleted` until then.
- Restoring such a backup brings the account back. Delete it again after that.

### Inactive accounts

An account that nobody used for 3 months is inactive: the Accounts page shows that, and its user gets an email every 2 weeks with the
day that the account and all its data will be deleted. After 7 months without use it is deleted, like above. Both numbers are on the
Accounts page, where you can also turn it off. A task on the Scheduled Tasks page does it once a day.

- Opening any page while signed in counts as use, and so do programs with an API key. An open page and the browser plugin ask for alerts
  by themselves, so those count too. Getting alerts by email doesn't. Any use stops the emails, and the months start again.
- Accounts of administrators are never deleted like this, and neither are accounts that are switched off.
- Without emails nothing is deleted. They need email on the Settings page, and the address of the app on the Accounts page. There are
  always at least 30 days between the first email and deleting. When the app was off or the emails failed for a while, it takes longer.
- The app didn't keep the last use before it had this rule, so for accounts from before that the months start at the update.

## Reports

The Reports page shows how many accounts, notebooks, notes, projects and tasks there are, and how that grows. It only has numbers, and
doesn't count what is in the trash, or the Inbox as a notebook. Tasks that are done do count.

- A scheduled task counts every hour, and keeps the last count of each day (in UTC). Growth shows from the first count on: what was there
  before that can't be counted afterwards. Days that the app didn't run are missing.
- The role Reporting only sees the totals, and only of days with at least 5 accounts. Seeing the counts of each account is another
  permission, that Support has too.

## Limits

A role can limit how many notes, notebooks, tasks and projects someone has, and how many megabytes their texts and files take together.
Set them at Settings, Roles. For everyone, use the role User. Someone sees what they use at Settings.

- With several roles the highest limit counts. An administrator has no limits. A role with an empty field changes nothing.
- What is in the trash and the Inbox don't count. Tasks that are done do.
- At a limit nothing can be added there, but everything can still be changed, finished and deleted.
- The last thing that someone saves can go over the megabytes. After that they can't add or change texts and files, unless a change brings
  them under the limit again. Finishing, moving, pinning and deleting always work.
- Restoring from the trash can go over a limit once. After that nothing more can be restored there.
- An import that goes over a limit adds nothing at all.

## Forgot your password?

Click "I forgot my password" on the login page, and enter your email. You get a link to choose a new password, that works once,
for an hour. This needs email on the Settings page, and the address of the app on the Accounts page. A new password signs you out
everywhere, but API keys keep working.

Without email, or when it doesn't work, click Make a Code on the same page. The app writes a code to `Presentation/ForeverNote.MVC/App_Data/PasswordReset.txt`,
together with the emails of the accounts. With that code you can choose a new password. It works once, for 15 minutes.

Who manages accounts can also email someone a link from the Accounts page. The `password_resets` table shows when codes and links
were made and used, for a year. It has a hash of each one, not the code itself.

## Backups

The app backs up the database once a day while it runs. If the last backup is more than a day old when the app starts,
it makes one right away. It keeps the newest 30.

This is a task of the built-in scheduler. The Scheduled Tasks page shows when it ran last, and has its settings and a
Run Now button. If a backup fails, the Home page shows a warning and the app tries again after an hour.

You can also run these yourself, from the root of the repository in PowerShell. Docker has to be running.

```powershell
.\scripts\Backup-Database.ps1                   # save the database now
.\scripts\Restore-Database.ps1                  # list the backups
.\scripts\Restore-Database.ps1 <file name>      # stop the app first; asks for confirmation
```

The backups are in `Presentation/ForeverNote.MVC/App_Data/Backups`. Git ignores that folder, so `git clean -x` deletes it.
The files aren't encrypted.

To protect against a broken drive, set a second backup folder on the Scheduled Tasks page, for example on a USB drive or in a
folder that is synced to the cloud. The app copies every backup to it, also the ones that the script makes, and keeps the
newest 30 there. When its drive isn't connected, the Home page shows a warning, and the app catches up within an hour after
it is back. To restore from it:

```powershell
.\scripts\Restore-Database.ps1 <file name> -Folder "E:\ForeverNote Backups"
```

## Emails

The app sends emails for alerts, forgotten passwords, invitations, registering and inactive accounts. They go through a queue in the
database: the app tries to send each one right away, and when that doesn't work again after 1, 5 and 15 minutes and then every hour, for
a day. A link for a new password only for an hour, because it doesn't work after that. The test on the Settings page isn't queued.

- Settings, Email, Emails shows what is waiting, what was sent and what wasn't, with the problem. It never shows the text or the
  subject. You can try again right away there, or cancel an email.
- The text is encrypted, because some have a link that lets someone in, and it is removed after sending. The rest is deleted after 30 days.
- The task "Send the emails that are waiting" on the Scheduled Tasks page tries again. When you turn it off, all emails wait, until
  they are too old.

### Changing the texts

Settings, Email, Email texts has the subject and the text of every email. Only an administrator can change them, and not everyone who can
change the settings: people trust these emails, and a text can have any link. The access log shows who changed one.

- An email is plain text, or HTML when you turn that on. Then there is an editor with formatting, and with the HTML code behind the button
  `</>`. The app sends a plain text with it, for mail programs that don't show HTML. Scripts and forms are removed.
- Words between braces are filled in, like `{Link}`. The page shows which ones an email has. A text can't be saved without the ones that
  it needs, like the link to choose a new password.
- Preview shows it with examples. Back to the Original brings back the text that the app came with.
- The texts are only in the database, in the table `message_templates`, so also in the backups. An email that is in the queue already keeps its text.

## Alerts

A note can have any number of alerts, once or repeating. When one goes off, every page of the app that is open shows it, and the
browser shows a notification if you allowed that. If no page says within two minutes that it showed the alert, the app emails it.
For each alert you can also choose both, only the browser, or only email.

- The app has to be running. If it wasn't, the alert goes off when it starts.
- A browser without an open page of the app counts as not open, unless it has the browser plugin. So does a page that the
  browser has put to sleep.
- Email needs an account to send with, on the Settings page. With Gmail that is an app password; with Proton Mail it is Proton Mail
  Bridge on this computer. The password is encrypted with the keys in `App_Data/DataProtectionKeys`. Those aren't in the
  backups, so enter it again after moving to another computer.
- Alerts go to the address that someone signs in with. Only when there is one administrator, that one gets them at the address on the
  Settings page.
- An email has the title of the note and the message of the alert, never the text of the note.
- Alerts of a note in the trash wait until it is restored. They are in the backups, but not in the export.

## Images, recordings and files

They are in the folder `Presentation/ForeverNote.MVC/App_Data/Files`, not in the database. The Settings page can change that to
another folder or to the database, and moves what is there already. Git ignores the folder, so **`git clean -x` deletes your
files**. When you put a new version of the app in place of an old one, keep the whole `App_Data`.

The database backups only have the list of these files. The second backup folder gets a copy of each file, in the folder
`forevernote_files`. Set one: without it there is only one copy. What you delete goes to the folder `Deleted` in both places,
and is really deleted when no backup from before that is left. That way restoring a backup brings back its files too.

To bring everything to another computer, restore the database from the second backup folder as above, and start the app. If that
folder has another path there, change it on the Scheduled Tasks page. The app copies the files that are missing from it.

## Trash

Notes, projects and tasks that are in the trash for 45 days are deleted forever, with their files. A task on the Scheduled Tasks page
does that once a day, for all accounts. What was in the trash before the app had this rule gets 45 days from the update. What is
deleted is still in the backups from before that.

When you put back an old backup, its trash may be over 45 days old, and is emptied soon after the app starts. To keep it, set
`DisableHostedService` to `true` in `App_Data/appsettings.json` before you start the app, and restore from the trash what you need.
Set it back after that: it also stops the backups and the alerts.

## Export and import

The Export All button on the Notes page downloads a ZIP file with a folder per notebook, a web page per note, and the
images, recordings and files. Extract it and open `index.html`. It is for reading the notes without the app, and doesn't have the notes in the
trash.

The Import button on the same page loads such a ZIP file back in, from `notes.json`, the images, the recordings and the files. It adds the notebooks and
notes that aren't in the app yet, and never changes or deletes what is there. Exports from before `notes.json` existed can't
be imported. To put everything back as it was, including the trash, use the backups.

## Browser plugin

The plugin saves the article of a page, the text that you selected, or only the link as a note. It can also make a task of the
page, with or without a note, and it shows the alerts of your notes, without an open page of the app. It works in Edge, Chrome and Firefox.

Build the solution once. That also downloads a library that the plugin needs. Then, in Edge or Chrome:

1. Open `edge://extensions` or `chrome://extensions`, and turn on Developer mode.
2. Click "Load unpacked" and choose the folder `Presentation/ForeverNote.BrowserPlugin/plugin`. The browser keeps using that
   folder, so don't move it.

In Firefox, make a ZIP file of the plugin with `.\scripts\Pack-Plugin.ps1`. It goes to `Presentation/ForeverNote.BrowserPlugin/bin`.
What to do with it depends on the Firefox that you have:

- Firefox Developer Edition: open `about:config` and set `xpinstall.signatures.required` to `false`. Then open `about:addons`,
  and choose "Install Add-on From File" behind the gear.
- The normal Firefox only keeps plugins that Mozilla signed. Upload the ZIP file at https://addons.mozilla.org/developers/,
  and choose to distribute it yourself, so it isn't listed for others. Open the signed file that you get back in Firefox.
  Mozilla signs a version once, so raise `version` in `plugin/manifest.json` after a change.
- To try it: open `about:debugging#/runtime/this-firefox`, click "Load Temporary Add-on" and choose the ZIP file. It is gone
  when Firefox closes.

Connect it to your notes:

1. In ForeverNote, make a key at Settings, API keys. "Add notes and tasks" is enough, with "And see alerts" for the alerts. For a key
   that you have already, click Allow Alerts next to it.
2. Click the ForeverNote button in the browser (it can be behind the puzzle piece), then Settings, and enter the key.
   To save images too, allow that on the same page.

The plugin asks for the alerts twice a minute, and shows them as a notification of the browser. In Edge and Chrome that has a
Dismiss button; in Firefox, click it and dismiss the alert in ForeverNote. While a page of ForeverNote is open, the page shows
the alert, and the plugin only does when the page didn't. An alert that the plugin showed isn't emailed, unless you chose both.

Alt+Shift+N opens the plugin as well. The app has to run while you save. After a change to the plugin, click its reload
button on the page of the extensions in Edge or Chrome. In Firefox, install the new version.

## Tests

Docker has to be running, with the database of `docker-compose.yml`. From the root of the repository:

```powershell
dotnet test Tests/ForeverNote.Tests                                  # all of them, in about a minute
dotnet test Tests/ForeverNote.Tests --filter FullyQualifiedName~NotebooksTests
```

They also run in the Test Explorer of Visual Studio. The tests start the real app, with a temporary folder and an empty
database that is deleted afterwards (`forevernote_test_...`). They never open the database with your notes, so the app can stay
open. The ones in the `Browser` folder use Microsoft Edge, without showing it. `ScreenTests` checks the app on two sizes of
phone, a tablet and a computer, in portrait and in landscape. For one of them: `--filter FullyQualifiedName~TabletTests`.

To use another Postgres server, set `FOREVERNOTE_TEST_POSTGRES` to its connection string. The test of the backups only works
with the container of `docker-compose.yml`.
