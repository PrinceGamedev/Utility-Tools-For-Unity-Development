# Logic once, in C#

When a screen does more than open and close, **its logic is one plain C# file**. The page runs that same file, so what was tried in the browser is what Unity does. Nothing is written twice, in no direction.

**Unity never compiles while you make the mock-up:** the file lies in the preview's folder, outside `Assets/`, until the pick is final. Then it moves into the game once, unchanged.

1. **Write it** beside `page.js`, such as `<folder>/ShopLogic.cs`:
```csharp
using System; using UtilityTools.Motion;
public interface IShopGame { int Coins { get; } bool Pay(int coins); }      // what it needs from the game
public sealed class ShopLogic {
    readonly IScreen m_View; readonly IShopGame m_Game;                     // IScreen: Show, Play, SetText, SetNumber, Clicked
    public ShopLogic(IScreen view, IShopGame game) { m_View = view; m_Game = game; m_View.Clicked += Tapped; }
    public void Open() { m_View.SetNumber("coins", m_Game.Coins, m_Game.Coins - 900); m_View.Show(m_Game.Coins >= 900 ? "enough" : "poor", "open"); }
    void Tapped(string button) { if (button == "buy" && m_Game.Pay(900)) m_View.Play("pay"); }
}
```
2. **Give it to the page:** in `art.json` `"@logic": "<folder>/ShopLogic.cs"`, the path from the project's folder (a list for several files), and in `page.js` a pretend game for each kind of player:
```js
logic: [{ name: "Rich player", run(view, L, say) {
  const game = { Coins: 1250, Pay(n) { this.Coins -= n; say("paid " + n); return true; } };
  new L.ShopLogic(view, game).Open(); } }],
```
3. **Check it:** `python P/film.py play <page>` taps every button after every other, three deep, and says what happened. Read those lines against the rules of the game. The person gets a button for each player.
4. **When it is picked,** move the file into the game's scripts (`git mv` if it is tracked) and change the path in `art.json`, so there is still only one. A small MonoBehaviour gives it the real things: `new ShopLogic(GetComponent<MotionPlayer>(), this).Open();`

**Plain C# only.** No Unity, no `DateTime` (give the time as a number), no `Random` (give a `Func<int, int>`), no `async`, `ref`, `out` of your own, structs or `Sort` (use `OrderBy`). `List`, `Dictionary`, arrays with one or two sizes, `foreach`,
`switch`, events, lambdas and the usual LINQ work. What can't be the same is refused with its line and what to write instead; never work around it in `page.js`.

**Not for the page:** saving, ads, purchases, sounds, and the game's core rules that already exist in Unity. They stay behind the interface.
