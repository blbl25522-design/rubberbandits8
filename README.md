# Rubber Bandits — 8 Players (RubberBandits8)

A BepInEx mod for **Rubber Bandits** (Steam, PC) that raises local multiplayer from **4 to 8 players** on one PC.

Download: `RubberBandits8-v1.1.0.zip` from [Releases](../../releases).

![8 players in a match](images/match-8-players.jpg)
![Points screen with 8 players](images/points-screen-8.jpg)
![Win screen: top 4 on the podium, places 5-8 in the cell](images/win-screen-cell.png)
![Next-game vote with 8 players](images/vote-8.png)
![Game rules menu with 8 players in the top bar](images/rules-menu-8.jpg)

## What it does

- **8 local players**, one controller each. Players 5-8 join in the hideout the same way as players 1-4.
- **4 new player colours** for players 5-8: red, yellow, cyan, pink.
- **Top bar** shows 8 player cards in two rows.
- **Points screen** after each round lists all 8 players with their scores.
- **Round points for 8**: 7 / 5 / 4 / 3 / 2 / 1 / 0 / 0, so only the last two places get nothing. With 4 players or fewer the game's own 7 / 4 / 2 / 0 is kept.
- **Next-game vote** shows all 8 players; everyone moves their own pawn and votes.
- **Spread-out spawns**: when a level has only 4 spawn points, players 5-8 start at their own free spots instead of on top of someone.
- **Win screen**: places 1-4 stand on the podium, places 5-8 go in a cell behind it. Players in the cell do not hold up "walk left to continue".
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
- Local play on one PC. Online play has not been tested.
- Tested with virtual controllers; feedback from real 8-controller sessions is welcome.

---

## بالعربي

مود للعبة **Rubber Bandits** يرفع عدد اللاعبين المحليين من **4 إلى 8** على جهاز واحد.

- 8 لاعبين، يد تحكم لكل لاعب. اللاعبون 5-8 يدخلون من الهايد أوت مثل اللاعبين 1-4.
- 4 ألوان جديدة للاعبين 5-8: أحمر، أصفر، سماوي، وردي.
- الشريط العلوي يعرض 8 بطاقات في صفين، وشاشة النقاط بعد كل جولة تعرض الثمانية.
- نقاط الجولة لثمانية لاعبين: 7 / 5 / 4 / 3 / 2 / 1 / 0 / 0 (الصفر للمركزين الأخيرين فقط). مع 4 لاعبين أو أقل يبقى توزيع اللعبة الأصلي 7 / 4 / 2 / 0.
- شاشة التصويت على اللعبة التالية تعرض الثمانية، وكل لاعب يصوّت بقطعته.
- اللاعبون 5-8 يبدأون في أماكن مستقلة ومتباعدة، لا فوق لاعب آخر.
- شاشة الفوز: الأربعة الأوائل على المنصة، والمراكز 5-8 في زنزانة خلفها.
- المباراة كاملة تعمل بـ8 لاعبين: قواعد اللعبة، الجولات، النقاط، التصويت، شاشة الفوز.

### التثبيت
1. أغلق اللعبة.
2. فك ضغط الملف وانسخ **كل محتوياته** إلى مجلد اللعبة بجانب `RubberBandits.exe`
   (من Steam: كليك يمين على اللعبة ← Manage ← Browse local files).
3. شغّل اللعبة من Steam. أول تشغيل يأخذ دقيقة أو دقيقتين.

للإزالة: احذف `winhttp.dll` من مجلد اللعبة.

### ملاحظات
- ويندوز يدعم 4 يدات Xbox فقط عبر XInput؛ للاعبين الإضافيين استخدم يدات PlayStation أو يدات عامة أو برنامج تحويل.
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
- Made with the help of Claude (AI).

Rubber Bandits belongs to its developers (Flashbulb Games) and publisher. This is an unofficial fan mod for local play.

License: MIT (mod source code).
