// A starting point for /animation-lab: one moment, versions that tell different stories. Put the real screen and art around it.
// Set size, match and background from project.md.
Preview.start({
  title: "Chest reward", lead: "The chest arrives and gives its coins.", code: "CHEST", round: 1, about: "reward-appears",
  size: [1080, 1920], match: 0, background: "#234a8f",
  versions: [
    { id: "A", name: "Drop", story: "It falls from above, lands heavily and settles." },
    { id: "B", name: "Hop", story: "It is already there, gets ready, hops and opens in the air." },
    { id: "C", name: "Pull", story: "Light gathers in the middle, then the chest is there." },
  ],

  build(s, { version }) {
    const x = s.w / 2, y = s.h / 2 + 100;
    s.box("floor", { x, y: y + 190, w: 700, h: 24, colour: "#1a3768", round: 12 });
    const chest = s.box("chest", { x, y, w: 340, h: 340, colour: "#ff9d3c", round: 50, pivot: [.5, 1] });      // pivot at its foot: it squashes onto the floor
    const coins = s.text("coins", "0", { x, y: y - 420, size: 120, w: 600, count: 0, outline: [8, "#16305f"] });
    let hit = 0;

    if (version === "A") {
      s.move(chest, { y: [-1300, 0] }, 0, .34, "InQuad");                                    // act
      s.move(chest, { scaleX: [1, 1.16], scaleY: [1, .8] }, hit = .34, .07);                 // hit
      s.move(chest, { scaleX: 1, scaleY: 1 }, .41, .3, "OutBack", 2.2);                      // settle
    }
    if (version === "B") {
      s.move(chest, { scaleX: [1, 1.1], scaleY: [1, .84] }, .1, .14);                        // get ready
      s.move(chest, { scaleX: .94, scaleY: 1.08 }, .24, .1);
      s.move(chest, { lift: [0, 220] }, .24, .42, "Linear"); s.move(chest, { turn: [0, -7] }, .24, .2); s.move(chest, { turn: 0 }, .44, .2);
      s.move(chest, { scaleX: 1.12, scaleY: .86 }, hit = .66, .06); s.move(chest, { scaleX: 1, scaleY: 1 }, .72, .26, "OutBack");
    }
    if (version === "C") {
      s.particles("gather", { picture: "glow", count: 18, over: .3, shape: "ring", radius: 60, speed: [30, 90], size: [40, 80], life: [.25, .4], colours: ["#ffe9a0"] }, 0, [x, y]);
      s.move(chest, { scale: [0, 1] }, hit = .38, .32, "OutBack", 2.4); s.move(chest, { flash: [1, 0] }, .38, .3, "InQuad");
    }

    if (version !== "C") for (const side of [-1, 1])
      s.particles("dust" + side, { picture: "smoke", count: 7, angle: side * 78, spread: 24, speed: [200, 420], drag: 4, size: [70, 130], life: [.35, .6], grow: [.5, 1, 1.4], alpha: .6 }, hit, [x + side * 150, y + 170]);
    s.move(coins, { alpha: [0, 1], y: [80, 0] }, hit + .15, .25, "OutBack");
    s.move(coins, { count: [0, 500] }, hit + .25, .5, "OutQuad");
  },
});
