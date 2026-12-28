// A starting point for /mockup. Set size, match and background from project.md, and replace the boxes with the game's own art (art.json) and real values:
//   s.picture("panel", { x, y, w: 900, h: 1000 }), and s.row(...) for an icon with a number.
Preview.start({
  title: "Daily reward", lead: "Tap the buttons. Try every state.", code: "DAILY", round: 1, about: "popup-opens",
  size: [1080, 1920], match: 0, background: "#234a8f",
  versions: [
    { id: "A", name: "One big gift", story: "Today's reward fills the panel. The week is a small row under it." },
    { id: "B", name: "The week", story: "All days in one list, today stands out." },
  ],
  states: [{ id: "ready", name: "Ready" }, { id: "claimed", name: "Claimed" }, { id: "big", name: "Largest values" }],
  moments: [{ id: "open", name: "Open" }, { id: "claim", name: "Claim" }],
  shapes: [{ id: "tall", name: "Tall phone", of: [1080, 2640] }, { id: "tablet", name: "Tablet", of: [1536, 2048] }],

  build(s, { version, state, moment }) {
    const x = s.w / 2, y = s.h / 2, amount = state === "big" ? 1250000 : 50, claimed = state === "claimed";
    const panel = s.box("panel", { x, y, w: 900, h: 1000, colour: "#fff4dc", round: 60 });
    const title = s.text("title", "Daily Reward", { x, y: y - 590, size: 110, w: 980, outline: [8, "#16305f"], drop: [8, "#10244a"] });

    const parts = [panel, title];
    if (version === "A") {
      parts.push(s.box("gift", { x, y: y - 160, w: 360, h: 360, colour: "#ff9d3c", round: 50 }));
      parts.push(s.text("amount", "+" + amount.toLocaleString("en-US"), { x, y: y + 110, size: 90, w: 700, colour: "#7a4310" }));
      for (let i = 0; i < 7; i++) parts.push(s.box("day" + i, { x: x - 330 + i * 110, y: y + 260, w: 90, h: 90, colour: i < 2 ? "#6fcf5f" : i === 2 ? "#ffcf5c" : "#e0cfa8", round: 24 }));
    } else {
      for (let i = 0; i < 5; i++) {
        const row = s.box("day" + i, { x, y: y - 330 + i * 145, w: 800, h: 125, colour: i === 2 ? "#ffcf5c" : "#f0dfb8", round: 30 });
        s.text("name" + i, "Day " + (i + 1), { in: row, x: 150, y: 62, size: 52, w: 240, colour: "#7a4310" });
        s.text("prize" + i, "+" + (amount * (i + 1)).toLocaleString("en-US"), { in: row, x: 620, y: 62, size: 52, w: 300, colour: "#7a4310" });
        parts.push(row);
      }
    }

    const claim = s.box("claim", { x, y: y + 610, w: 460, h: 150, colour: claimed ? "#8d99ab" : "#4cc13a", round: 50 });
    s.text("claimText", claimed ? "Come back tomorrow" : "Claim", { in: claim, x: 230, y: 75, size: 64, w: 410 });      // in the button, so it does not cover it
    s.button(claim, claimed ? "does nothing: already claimed" : { moment: "claim" });
    const close = s.box("close", { x: x + 420, y: y - 480, w: 110, h: 110, colour: "#e2574c", round: 55 });
    s.text("closeText", "X", { in: close, x: 55, y: 55, size: 60 });
    s.button(close, "goes back to Home");
    parts.push(claim, close);

    if (moment === "open") parts.forEach((p, i) => s.move(p, { alpha: [0, 1], y: [50, 0] }, i * .06, .28));
    if (moment === "claim") { s.move(claim, { scale: [1, .92] }, 0, .07); s.move(claim, { scale: 1 }, .07, .2, "OutBack"); }
  },
});
