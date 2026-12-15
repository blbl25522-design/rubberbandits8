# Rubber Bandits — 8 Players (RubberBandits8)

A BepInEx mod for **Rubber Bandits** (Steam, PC) that raises local multiplayer from **4 to 8 players** on one PC.

Download: `RubberBandits8-v1.0.0.zip` from [Releases](../../releases).

![8 players in a match](images/match-8-players.jpg)
![Points screen with 8 players](images/points-screen-8.jpg)
![Win screen](images/win-screen-8.jpg)
![Game rules menu with 8 players in the top bar](images/rules-menu-8.jpg)

## What it does

- **8 local players**, one controller each. Players 5-8 join in the hideout the same way as players 1-4.
- **4 new player colours** for players 5-8: red, yellow, cyan, pink.
- **Top bar** shows 8 player cards in two rows.
- **Points screen** after each round lists all 8 players with their scores.
- The **whole match works with 8**: game rules menu, rounds in every mode, points screen, next-game vote, win screen and back to a new match.

Under the hood it lifts the 4-player limits in the game's own netcode (replicated lists, team ids, per-player arrays), the input loop, spawning, colours and UI. The changes are in [`RubberBandits8/`](RubberBandits8).

## Install

1. Close the game.
2. Unzip and copy **everything** into the game folder, next to `RubberBandits.exe`
   (Steam: right-click the game > Manage > Browse local files).
3. Start the game from Steam. The first launch takes a minute or two while BepInEx prepares its files.

The zip contains **BepInEx 6 (IL2CPP, build 793)**. Made for game version **1.9.0.32010**.

**Uninstall**: delete `winhttp.dll` (or the whole `BepInEx` folder) from the game folder.

## Known limits

- Windows exposes only **4 Xbox controllers** through XInput. For more than 4, use other pad types (PlayStation, generic) for the extra players, or a remapping tool.
- Places 5-8 in a round earn 0 points (the game's own scale is 7 / 4 / 2 / 0).
- The next-game **vote screen** shows the first 4 players only; its timer still moves the game on.
- Some levels have only 4 spawn points, so two players can start at the same spot.
- Local play on one PC. Online play has not been tested.
- Tested with virtual controllers; feedback from real 8-controller sessions is welcome.

---

## بالعربي

مود للعبة **Rubber Bandits** يرفع عدد اللاعبين المحليين من **4 إلى 8** على جهاز واحد.

- 8 لاعبين، يد تحكم لكل لاعب. اللاعبون 5-8 يدخلون من الهايد أوت مثل اللاعبين 1-4.
- 4 ألوان جديدة للاعبين 5-8: أحمر، أصفر، سماوي، وردي.
- الشريط العلوي يعرض 8 بطاقات في صفين، وشاشة النقاط بعد كل جولة تعرض الثمانية.
- المباراة كاملة تعمل بـ8 لاعبين: قواعد اللعبة، الجولات، النقاط، التصويت، شاشة الفوز.

### التثبيت
1. أغلق اللعبة.
2. فك ضغط الملف وانسخ **كل محتوياته** إلى مجلد اللعبة بجانب `RubberBandits.exe`
   (من Steam: كليك يمين على اللعبة ← Manage ← Browse local files).
3. شغّل اللعبة من Steam. أول تشغيل يأخذ دقيقة أو دقيقتين.

للإزالة: احذف `winhttp.dll` من مجلد اللعبة.

### ملاحظات
- ويندوز يدعم 4 يدات Xbox فقط عبر XInput؛ للاعبين الإضافيين استخدم يدات PlayStation أو يدات عامة أو برنامج تحويل.
- المراكز من 5 إلى 8 في الجولة لا تأخذ نقاطاً (توزيع اللعبة الأصلي 7 / 4 / 2 / 0).
- شاشة التصويت على اللعبة التالية تعرض أول 4 لاعبين فقط.
- اللعبة معرّبة أصلاً، والمود لا يغيّر اللغة.
- المود للعب المحلي فقط.

---

## Build

Needs the .NET 6 SDK and the game with the release zip installed and launched once (so `BepInEx\interop` exists):

```
cd RubberBandits8
dotnet build -c Release -p:GameDir="C:\Program Files (x86)\Steam\steamapps\common\RubberBandits"
```

Game assemblies are referenced from your own install; none are included here.

## Credits

- [BepInEx](https://github.com/BepInEx/BepInEx), [Il2CppInterop](https://github.com/BepInEx/Il2CppInterop) and [Harmony](https://github.com/pardeike/Harmony).

Rubber Bandits belongs to its developers (Flashbulb Games) and publisher. This is an unofficial fan mod for local play.

License: MIT (mod source code).
