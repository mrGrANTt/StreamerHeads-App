var multiplyer = 0.5;
var interval = 1;
var paused = false;

const margin = 10;
const main = document.getElementById("main");

class Head {
    posX;
    posY;
    velX;
    velY;

    static randomPosition(min, max) {
        if (max <= min) return min;
        return Math.random() * (max - min) + min;
    }

    static randomVelocity() {
        return Math.random() > 0.5 ? 1 : -1;
    }

    constructor() {
        this.posX = 0;
        this.posY = 0;
        this.velX = Head.randomVelocity();
        this.velY = Head.randomVelocity();
    }
}

var rendered = new Map();

function move() {
    if (paused) return;

    var els = document.getElementsByClassName("player_heads");

    var width = main.clientWidth;
    var height = main.clientHeight;

    for (var i = 0; i < els.length; i++) {
        var el = els[i];
        var name = el.firstElementChild.textContent;
        var head = rendered.get(name);

        if (!head) continue;

        // Учитываем размер самого объекта
        var maxX = width - el.offsetWidth - margin;
        var maxY = height - el.offsetHeight - margin;

        // Если объект ещё не получил координаты
        if (head.posX === 0 && head.posY === 0) {
            head.posX = Head.randomPosition(margin, Math.max(margin, maxX));
            head.posY = Head.randomPosition(margin, Math.max(margin, maxY));
        }

        // Движение по Y
        var newY = head.posY + head.velY * multiplyer;

        if (newY >= maxY || newY <= margin) {
            head.velY = -head.velY;
            newY = head.posY + head.velY * multiplyer;
        }

        // Ограничиваем координаты, если окно изменилось
        newY = Math.max(margin, Math.min(newY, maxY));
        head.posY = newY;

        // Движение по X
        var newX = head.posX + head.velX * multiplyer;

        if (newX >= maxX || newX <= margin) {
            head.velX = -head.velX;
            newX = head.posX + head.velX * multiplyer;
        }

        // Ограничиваем координаты, если окно изменилось
        newX = Math.max(margin, Math.min(newX, maxX));
        head.posX = newX;

        el.style.top = head.posY + "px";
        el.style.left = head.posX + "px";
    }
}

setInterval(move, interval);