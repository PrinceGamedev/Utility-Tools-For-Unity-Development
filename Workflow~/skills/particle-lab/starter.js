// A starting point for /particle-lab: one thing that breaks, in several ways. Use the game's real object and background.
const KINDS = { berry: { body: "#e8476a", dark: "#a81f45", light: "#ffb3c4" }, leaf: { body: "#4cb648", dark: "#23782a", light: "#c4f0a8" } };

// Set size, match and background from project.md.
Preview.start({
  title: "Block break", lead: "One block breaks. Three materials.", code: "BREAK", round: 1, about: "breaks",
  size: [1080, 1920], match: 0, background: "#234a8f",
  versions: [
    { id: "A", name: "Splinters", story: "Hard: it cracks into chips that fall." },
    { id: "B", name: "Splash", story: "Soft: it bursts into drops with a short spray." },
    { id: "C", name: "Puff", story: "Light: it lets go and drifts away." },
  ],
  states: [{ id: "berry", name: "Berry" }, { id: "leaf", name: "Leaf" }],

  build(s, { version, state }) {
    const x = s.w / 2, y = s.h / 2, k = KINDS[state], hit = .12;
    for (let i = 0; i < 9; i++) if (i !== 4) s.box("cell" + i, { x: x - 150 + i % 3 * 150, y: y - 150 + Math.floor(i / 3) * 150, w: 140, h: 140, colour: "#1c3c74", round: 22, extra: true });      // scenery
    const block = s.box("block", { x, y, w: 140, h: 140, colour: k.body, round: 22 });

    // 1. the thing itself answers first
    s.move(block, { scale: [1, 1.12], flash: [0, .8] }, 0, hit, "OutQuad");
    s.move(block, { scale: .3, alpha: 0 }, hit, .08, "InQuad");

    // 2. its material
    if (version === "A") {
      s.particles("chips", { picture: "chip", count: 12, speed: [250, 620], gravity: 1500, size: [30, 64], spin: [-420, 420], life: [.5, .8], colours: [k.body, k.dark], fadeIn: 0, fadeOut: .25, grow: [1, 1, .8] }, hit, [x, y]);
      s.particles("dust", { picture: "smoke", count: 6, speed: [40, 130], drag: 3, size: [90, 150], life: [.4, .7], colours: [k.light], alpha: .4, grow: [.6, 1, 1.3] }, hit, [x, y]);
    }
    if (version === "B") {
      s.particles("drops", { picture: "dot", count: 16, angle: 0, spread: 200, speed: [300, 700], gravity: 1700, size: [16, 44], life: [.45, .75], colours: [k.body, k.light], fadeIn: .05, fadeOut: .3, grow: [.8, 1, .5] }, hit, [x, y]);
      s.particles("spray", { picture: "streak", count: 9, speed: [500, 800], drag: 6, size: [90, 150], life: [.18, .3], along: true, colours: [k.light] }, hit, [x, y]);
    }
    if (version === "C") {
      s.particles("fluff", { picture: "smoke", count: 10, shape: "circle", radius: 50, speed: [60, 170], drag: 2, gravity: -120, size: [60, 120], life: [.6, 1], colours: [k.body, k.light], fadeIn: .1, fadeOut: .7, alpha: .8, grow: [.6, 1, 1.4] }, hit, [x, y]);
      s.particles("motes", { picture: "glow", count: 8, shape: "circle", radius: 70, speed: [20, 90], gravity: -160, size: [16, 30], life: [.7, 1.1], colours: [k.light] }, hit + .05, [x, y]);
    }
  },
});
