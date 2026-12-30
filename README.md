# Sweep

Tired of old files piling up? Sweep clears them out of the folders you choose.

## Download

[Get the latest version](https://github.com/madebykushagra/sweep/releases/latest). Windows may warn that the app is unrecognised because it isn't code-signed: choose **More info**, then **Run anyway**.

## Using it

1. Keep `Sweep.exe` in its own folder, such as `Documents\Sweep`. Don't put it inside a folder you want cleaned.
2. Open it, click **Add folder**, set your rule, click **Preview**, then **Turn on rule**.
3. Close the window. Windows Task Scheduler runs it from then on, so nothing stays running.

For the first 7 days, and until you have accepted one cleanup, it asks before acting. After that it works quietly.

## Where your files go

- To the Recycle Bin. If a file can't go there, it is left alone.
- They still take up space until you empty the bin.
- In a OneDrive folder, they are removed from OneDrive too (into its Recycle Bin).

## Removing it

Switch off or remove all rules, then delete the folder and `%APPDATA%\Sweep`.

## Building it yourself

Double-click `build.bat`. It uses the C# compiler that already comes with Windows, so there is nothing to install. If the app is running, quit it first.

---

*Made by Kushagra*
