const heads = new Map();
let last = performance.now();

const MARGIN = 10;
const SPEED = 100;

function upsertHead(name) {
    let h = heads.get(name);
    if (!h) {
        h = createHeadElement(name);
        heads.set(name, h);
    }
    const v = Date.now();
    h.img0.src = `heads/${encodeURIComponent(name)}0.png?v=${v}`;
    h.img1.src = `heads/${encodeURIComponent(name)}1.png?v=${v}`;
}

function createHeadElement(name) {
    const container = document.createElement("div");
    container.className = "player_heads";
    container.dataset.name = name;

    const label = document.createElement("p");
    label.className = "name";
    label.textContent = name;

    const headDiv = document.createElement("div");
    headDiv.className = "head";

    const img0 = document.createElement("img");
    img0.className = "head0";
    img0.alt = "";
    img0.draggable = false;

    const img1 = document.createElement("img");
    img1.className = "head1";
    img1.alt = "";
    img1.draggable = false;

    headDiv.append(img0, img1);
    container.append(label, headDiv);
    main.appendChild(container);


    const w = container.offsetWidth;
    const h = container.offsetHeight;

    const maxX = Math.max(MARGIN, main.clientWidth - w - MARGIN);
    const maxY = Math.max(MARGIN, main.clientHeight - h - MARGIN);

    const head = {
        el: container,
        img0,
        img1,
        w,
        h,
        x: randomBetween(MARGIN, maxX),
        y: randomBetween(MARGIN, maxY),
        vx: Math.random() > 0.5 ? 1 : -1,
        vy: Math.random() > 0.5 ? 1 : -1,
    };

    container.style.transform = `translate(${head.x}px, ${head.y}px)`;

    return head;
}
function randomBetween(min, max) {
    return max <= min ? min : Math.random() * (max - min) + min;
}

function frame(now) {
    const dt = Math.min((now - last) / 1000, 0.1); last = now;
    const maxX = main.clientWidth - 10, maxY = main.clientHeight - 10;
    for (const h of heads.values()) {
        h.x += h.vx * SPEED * dt; h.y += h.vy * SPEED * dt;
        if (h.x <= 10 || h.x >= maxX - h.w) h.vx = -h.vx;
        if (h.y <= 10 || h.y >= maxY - h.h) h.vy = -h.vy;
        h.el.style.transform = `translate(${h.x}px, ${h.y}px)`;
    }
    requestAnimationFrame(frame);
}
requestAnimationFrame(frame);

function connect() {
    const ws = new WebSocket(`ws://${location.host}/ws`);
    ws.onmessage = e => { const d = JSON.parse(e.data); if (d.type === "skin") upsertHead(d.user); };
    ws.onclose = () => setTimeout(connect, 2000);
}
connect();