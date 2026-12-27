<<<<<<< HEAD
# Push-ups counter

A really small Windows app that counts your push-ups and times your horse stance, so you can train next to your PC and see your progress.

![The counter window and the progress charts](screenshot.png)

*Shown with sample data.*

## Download

1. Download [PushUps.exe](https://github.com/MarimoNek/push-ups-counter-app/releases/latest/download/PushUps.exe).
2. Double-click it. There is nothing to install.
3. Choose where to save your history, or keep the suggested folder, and press **Start**.

Works on 64-bit Windows 10 and 11.

Windows may show "Windows protected your PC", because the app is not signed. Click **More info**, then **Run anyway**. If it still does not open, right-click `PushUps.exe`, choose **Properties**, tick **Unblock** and click **OK**.

## What it does

- **Push-ups:** type your reps, press Enter, and they are added to today's total.
- **Horse stance:** use the built-in timer, or type a time like `90` or `1:30`.
- **Progress:** see every set of the day, your total per day, and your best set over a week, a month or 3 months.
- **Small and out of the way:** it stays on top of other windows, and you can turn that off with the pin.

## Shortcuts

| Key | What it does |
| --- | --- |
| Enter | Add the set, or start and stop the timer |
| Esc | Clear the field, or cancel the timer |
| Ctrl+Z | Undo the last set |
| Ctrl+Tab | Switch exercise |

## Where your history is saved

In the folder you choose the first time you open the app. The suggested one is `PushUps` in your user folder. The app does not upload anything.

There are two plain files, `pushups.csv` and `horse-stance.csv`, so you can also open them in Excel.

**Want to move it later?** Close the app, move the folder, and open the app again. It notices the folder is gone and lets you choose the new place.

## Build it yourself

You need Windows and the [.NET SDK](https://dotnet.microsoft.com/download). Run this in the project folder:

```powershell
powershell -ExecutionPolicy Bypass -File .\build.ps1
```

The app is created at `build\PushUps.exe`.
=======
# Push-ups

A tiny Windows app that counts push-ups and times horse stance holds.
It saves your history and shows your progress in charts.
Just having it open reminds me to exercise a bit more every day.

## Download
Get PushUps.exe from the Releases page and double-click it.
Works on 64-bit Windows 10 and 11.
>>>>>>> 07455116022bc3500ac8264ba57366f59ffbed6d
