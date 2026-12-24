// Turns the pages of a .book like paper: the lower right corner rolls up and pulls the page over to the left.
// Blazor keeps the pages before and after in the document and changes the page once an arrow button is pressed;
// this script holds that press back until the page has turned. A swipe moves the paper with the finger.
(() => {
    const millis = 750;
    const calm = matchMedia('(prefers-reduced-motion: reduce)');
    let turning = null;
    let drag = null;
    let swiped = false;

    const frame = () => new Promise(requestAnimationFrame);

    // the part of a polygon on the side of a line where side(point) >= 0
    const cut = (points, side) => points.flatMap((p, i) => {
        const q = points[(i + 1) % points.length];
        const [a, b] = [side(p), side(q)];
        const crossing = a >= 0 === b >= 0 ? [] : [[p[0] + (q[0] - p[0]) * a / (a - b), p[1] + (q[1] - p[1]) * a / (a - b)]];
        return a >= 0 ? [p, ...crossing] : crossing;
    });

    const start = on => {
        const book = document.querySelector('.book');
        const button = book?.querySelector(`[data-turn=${on ? 'on' : 'back'}]`);
        const now = book?.querySelector('[data-place=now]');
        const other = book?.querySelector(`[data-place=${on ? 'on' : 'back'}]`);
        if (turning || !button || !other) return null;
        const canvas = document.createElement('canvas');
        canvas.className = 'paper';
        const scale = Math.min(2, devicePixelRatio);
        canvas.width = innerWidth * scale;
        canvas.height = innerHeight * scale;
        canvas.style.width = `${innerWidth}px`;
        canvas.style.height = `${innerHeight}px`;
        const pen = canvas.getContext('2d');
        pen.scale(scale, scale);
        book.append(canvas);
        book.dataset.turning = '';
        // the new page shows its top, wherever the old one is scrolled to
        other.style.top = `${scrollY}px`;
        const top = on ? now : other;
        top.style.zIndex = 2;
        return turning = { book, button, other, top, canvas, pen, on, share: on ? 0 : 1 };
    };

    // share 0: the page lies flat, 1: it is gone
    const draw = share => {
        const { top, pen } = turning;
        turning.share = share;
        const box = top.getBoundingClientRect();
        const nav = document.querySelector('.bottom-nav').getBoundingClientRect();
        const bottom = nav.top > innerHeight / 2 ? nav.top : innerHeight;
        const width = box.width;
        const height = Math.max(1, bottom - Math.max(0, box.top));
        const [left, upper] = [box.left, bottom - height];
        const page = [[0, 0], [width, 0], [width, height], [0, height]];

        // the page rolls around a cylinder: its axis starts across the corner and turns upright
        const radius = Math.min(width, height, 700) * .13 * Math.min(1, .25 + share * 2.5);
        const angle = .95 * (1 - share) ** 1.6;
        const [nx, ny] = [Math.cos(angle), Math.sin(angle)];
        const axis = (1 - share) * (width * nx + height * ny) - share * (left + radius * 2);
        const beyond = ([x, y]) => x * nx + y * ny - axis;

        const flat = cut(page, p => radius - beyond(p));
        top.style.clipPath = flat.length < 3 ? 'polygon(0 0, 0 0, 0 0)'
            : `polygon(${flat.map(([x, y]) => `${x}px ${y + upper - box.top}px`).join()})`;

        pen.clearRect(0, 0, innerWidth, innerHeight);
        const lifted = cut(page, p => beyond(p) - radius * Math.PI / 2);
        if (lifted.length < 3) return;
        const at = u => [left + (axis + u) * nx, upper + (axis + u) * ny];

        // shadow of the roll on the page below
        pen.save();
        pen.beginPath();
        pen.rect(left, upper, width, height);
        pen.clip();
        const shadow = pen.createLinearGradient(...at(radius), ...at(radius * 2.6));
        shadow.addColorStop(0, 'rgb(35 26 41 / .3)');
        shadow.addColorStop(1, 'rgb(35 26 41 / 0)');
        pen.fillStyle = shadow;
        pen.beginPath();
        cut(cut(page, p => beyond(p) - radius * .95), p => radius * 2.6 - beyond(p))
            .forEach(([x, y]) => pen.lineTo(left + x, upper + y));
        pen.fill();
        pen.restore();

        // back of the paper: its edges bend where they run over the roll
        pen.beginPath();
        lifted.forEach((p, i) => {
            const q = lifted[(i + 1) % lifted.length];
            for (let step = 0; step < 24; step++) {
                const x = p[0] + (q[0] - p[0]) * step / 24;
                const y = p[1] + (q[1] - p[1]) * step / 24;
                const far = beyond([x, y]);
                const move = (far < radius * Math.PI ? radius * Math.sin(far / radius) : radius * Math.PI - far) - far;
                pen.lineTo(left + x + move * nx, upper + y + move * ny);
            }
        });
        pen.closePath();
        const paper = pen.createLinearGradient(...at(radius), ...at(-radius * 2.5));
        for (const [stop, colour] of [[0, '#a9a49f'], [.07, '#d3cfc9'], [.17, '#fffefb'], [.3, '#efece6'], [.5, '#f7f5f0'], [1, '#fcfbf8']])
            paper.addColorStop(stop, colour);
        pen.fillStyle = paper;
        pen.shadowColor = 'rgb(35 26 41 / .35)';
        pen.shadowBlur = radius * .5;
        pen.fill();
        pen.shadowColor = 'transparent';
    };

    const move = async to => {
        const from = turning.share;
        const time = Math.max(200, millis * Math.abs(to - from));
        const begin = performance.now();
        for (let done = 0; done < 1;) {
            done = Math.min(1, (await frame() - begin) / time);
            const eased = done < .5 ? 2 * done * done : 1 - 2 * (1 - done) ** 2;
            draw(from + (to - from) * Math.max(0, eased));
        }
    };

    const finish = async turned => {
        await move(turning.on === turned ? 1 : 0);
        const { book, button, other, top, canvas } = turning;
        if (turned && button.isConnected) {
            button.click();
            for (let i = 0; i < 60 && other.dataset.place !== 'now'; i++) await frame();
            scrollTo(0, 0);
        }
        other.style.top = top.style.zIndex = top.style.clipPath = '';
        delete book.dataset.turning;
        canvas.remove();
        turning = null;
    };

    const turn = async on => {
        const started = start(on);
        if (!started) return;
        await started.other.querySelector('img.hero')?.decode().catch(() => { /* turns without the picture */ });
        await finish(true);
    };

    addEventListener('click', event => {
        // the end of a swipe is no tap; a press by this script goes through to Blazor
        const button = event.target.closest?.('.book [data-turn]');
        if (!event.isTrusted || !(swiped || button && !calm.matches)) return;
        event.preventDefault();
        event.stopPropagation();
        if (!swiped) turn(button.dataset.turn === 'on');
    }, true);

    addEventListener('keydown', event => {
        if (event.key !== 'ArrowLeft' && event.key !== 'ArrowRight' || event.altKey || event.ctrlKey || event.metaKey) return;
        if (event.target.closest?.('input, textarea, select, [role=dialog]')) return;
        const on = event.key === 'ArrowRight';
        if (calm.matches) document.querySelector(`.book [data-turn=${on ? 'on' : 'back'}]`)?.click();
        else turn(on);
    });

    addEventListener('pointerdown', event => {
        const target = event.target.closest?.('.book');
        if (!target || turning || calm.matches || !event.isPrimary || event.button !== 0) return;
        if (event.target.closest('button, .segmented') || event.pointerType === 'mouse' && !event.target.closest('.hero')) return;
        drag = { book: target, id: event.pointerId, x: event.clientX, y: event.clientY, at: event.timeStamp, moved: null };
    });

    addEventListener('pointermove', event => {
        if (!drag || event.pointerId !== drag.id) return;
        const dx = event.clientX - drag.x;
        if (drag.moved === null) {
            if (Math.abs(dx) < 8 || Math.abs(dx) < Math.abs(event.clientY - drag.y)) return;
            drag.on = dx < 0;
            if (!start(drag.on)) return void (drag = null);
            drag.book.setPointerCapture(drag.id);
        }
        drag.moved = Math.min(1, Math.max(0, (drag.on ? -dx : dx) / drag.book.clientWidth));
        draw(drag.on ? drag.moved * .85 : 1 - drag.moved * .85);
    });

    const release = event => {
        if (!drag || event.pointerId !== drag.id) return;
        const { moved, at } = drag;
        drag = null;
        if (moved === null) return;
        swiped = true;
        setTimeout(() => swiped = false, 50);
        const quick = moved > .06 && event.timeStamp - at < 300;
        finish(event.type === 'pointerup' && (quick || moved > .3));
    };
    addEventListener('pointerup', release);
    addEventListener('pointercancel', release);
})();
