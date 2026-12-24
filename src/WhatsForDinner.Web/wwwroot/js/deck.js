// Turns the pages of a .deck with the finger: the page follows it, letting go far enough presses the arrow button.
(() => {
    const turned = -120; // degrees, as .deck-page.before in app.css
    let drag = null;
    let swiped = false;

    const show = (page, share) => {
        page.style.transition = 'none';
        page.style.transform = `rotateY(${turned * share}deg)`;
        page.style.setProperty('--shade', share);
    };

    addEventListener('pointerdown', event => {
        const deck = event.target.closest?.('.deck');
        if (!deck || !event.isPrimary || event.button !== 0 || event.target.closest('button')) return;
        drag = { deck, id: event.pointerId, x: event.clientX, y: event.clientY, at: event.timeStamp, page: null, moved: 0 };
    });

    addEventListener('pointermove', event => {
        if (!drag || event.pointerId !== drag.id) return;
        const dx = event.clientX - drag.x;
        if (!drag.page) {
            if (Math.abs(dx) < 8 || Math.abs(dx) < Math.abs(event.clientY - drag.y)) return;
            const current = drag.deck.querySelector('.deck-page.current');
            drag.on = dx < 0;
            drag.button = drag.deck.querySelector(`[data-turn=${drag.on ? 'on' : 'back'}]`);
            if (drag.button.disabled) return void (drag = null);
            drag.page = drag.on ? current : current.previousElementSibling;
            drag.deck.setPointerCapture(drag.id);
        }
        drag.moved = Math.min(1, Math.max(0, (drag.on ? -dx : dx) / drag.deck.clientWidth));
        show(drag.page, drag.on ? drag.moved : 1 - drag.moved);
    });

    const release = event => {
        if (!drag || event.pointerId !== drag.id) return;
        const { page, button, moved, at } = drag;
        drag = null;
        if (!page) return;
        swiped = true;
        setTimeout(() => swiped = false, 50);
        const quick = moved > .06 && event.timeStamp - at < 300;
        // without the inline style the page moves on to where its class puts it
        page.removeAttribute('style');
        if (event.type === 'pointerup' && (quick || moved > .3)) button.click();
    };
    addEventListener('pointerup', release);
    addEventListener('pointercancel', release);

    // the end of a swipe is no tap on the recipe
    addEventListener('click', event => {
        if (!swiped || !event.isTrusted) return;
        event.preventDefault();
        event.stopPropagation();
    }, true);
    addEventListener('dragstart', event => {
        if (event.target.closest?.('.deck')) event.preventDefault();
    });
})();
