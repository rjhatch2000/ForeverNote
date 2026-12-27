# ForeverNote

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
The files aren't encrypted. To protect against a broken disk, copy them to another drive now and then.

## Export and import

The Export All button on the Notes page downloads a ZIP file with a folder per notebook, a web page per note, and the
images. Extract it and open `index.html`. It is for reading the notes without the app, and doesn't have the notes in the
trash.

The Import button on the same page loads such a ZIP file back in, from `notes.json` and the images. It adds the notebooks and
notes that aren't in the app yet, and never changes or deletes what is there. Exports from before `notes.json` existed can't
be imported. To put everything back as it was, including the trash, use the backups.
