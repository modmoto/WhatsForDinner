// Turns the picture of a .book like paper: its lower right corner rolls up and pulls it over to the left, the text
// below fades out and in.
// Blazor keeps the pages before and after in the document and changes the page once an arrow button is pressed;
// this script holds that press back until the picture has turned. A swipe over the picture moves the paper with the finger.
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
        const top = on ? now : other;
        book.dataset.turning = '';
        other.dataset.shown = '';
        top.dataset.top = '';
        const picture = top.querySelector('.hero');
        const [width, height] = [picture.offsetWidth, picture.offsetHeight];
        const scale = Math.min(2, devicePixelRatio);
        const canvas = document.createElement('canvas');
        canvas.className = 'paper';
        canvas.width = width * scale;
        canvas.height = height * scale;
        canvas.style.width = `${width}px`;
        canvas.style.height = `${height}px`;
        canvas.style.left = `${picture.offsetLeft}px`;
        const pen = canvas.getContext('2d');
        pen.scale(scale, scale);
        top.append(canvas);
        return turning = { button, book, other, top, picture, texts: [top, on ? other : now].map(leaf => leaf.querySelector('.sheet')), canvas, pen, width, height, on, share: on ? 0 : 1 };
    };

    // share 0: the picture lies flat, 1: it is gone
    const draw = share => {
        const { picture, texts, pen, width, height } = turning;
        turning.share = share;
        texts[0].style.setProperty('--shown', Math.max(0, 1 - 2.5 * share));
        texts[1].style.setProperty('--shown', Math.max(0, 2.5 * share - 1.5));
        const page = [[0, 0], [width, 0], [width, height], [0, height]];

        // the paper rolls around a cylinder: its axis starts across the corner and turns upright
        const radius = Math.min(width, height) * .15 * Math.min(1, .25 + share * 2.5);
        const angle = .95 * (1 - share) ** 1.6;
        const [nx, ny] = [Math.cos(angle), Math.sin(angle)];
        const axis = (1 - share) * (width * nx + height * ny) - share * radius * 2.6;
        const beyond = ([x, y]) => x * nx + y * ny - axis;

        const flat = cut(page, p => radius - beyond(p));
        picture.style.clipPath = flat.length < 3 ? 'polygon(0 0, 0 0, 0 0)'
            : `polygon(${flat.map(([x, y]) => `${x}px ${y}px`).join()})`;

        pen.clearRect(0, 0, width, height);
        const lifted = cut(page, p => beyond(p) - radius * Math.PI / 2);
        if (lifted.length < 3) return;
        const at = u => [(axis + u) * nx, (axis + u) * ny];

        // shadow of the roll on the picture below
        const shadow = pen.createLinearGradient(...at(radius), ...at(radius * 2.6));
        shadow.addColorStop(0, 'rgb(35 26 41 / .3)');
        shadow.addColorStop(1, 'rgb(35 26 41 / 0)');
        pen.fillStyle = shadow;
        pen.beginPath();
        cut(cut(page, p => beyond(p) - radius * .95), p => radius * 2.6 - beyond(p))
            .forEach(([x, y]) => pen.lineTo(x, y));
        pen.fill();

        // back of the paper: its edges bend where they run over the roll
        pen.beginPath();
        lifted.forEach((p, i) => {
            const q = lifted[(i + 1) % lifted.length];
            for (let step = 0; step < 24; step++) {
                const x = p[0] + (q[0] - p[0]) * step / 24;
                const y = p[1] + (q[1] - p[1]) * step / 24;
                const far = beyond([x, y]);
                const move = (far < radius * Math.PI ? radius * Math.sin(far / radius) : radius * Math.PI - far) - far;
                pen.lineTo(x + move * nx, y + move * ny);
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
        if (turned) scrollTo({ top: 0, behavior: 'smooth' });
        await move(turning.on === turned ? 1 : 0);
        const { book, button, other, top, picture, texts, canvas } = turning;
        if (turned && button.isConnected) {
            button.click();
            for (let i = 0; i < 60 && other.dataset.place !== 'now'; i++) await frame();
        }
        picture.style.clipPath = '';
        for (const text of texts) text.style.removeProperty('--shown');
        delete top.dataset.top;
        delete other.dataset.shown;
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
        const picture = event.target.closest?.('.book .hero');
        if (!picture || turning || calm.matches || !event.isPrimary || event.button !== 0) return;
        drag = { book: picture.closest('.book'), id: event.pointerId, x: event.clientX, y: event.clientY, at: event.timeStamp, moved: null };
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
