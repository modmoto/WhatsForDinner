// Presses a [data-auto-press] button before it is scrolled to, so a long list goes on by itself.
(() => {
    const near = new IntersectionObserver(entries => {
        for (const { isIntersecting, target } of entries)
            if (isIntersecting && !target.disabled) target.click();
    }, { rootMargin: '0px 0px 1200px 0px' });
    // observing anew reports again, also for a button that is still near
    const watch = button => {
        near.unobserve(button);
        near.observe(button);
    };

    new MutationObserver(changes => {
        for (const change of changes)
            if (change.type === 'attributes') {
                if (change.target.matches('[data-auto-press]:not(:disabled)')) watch(change.target);
            } else
                for (const node of change.addedNodes)
                    if (node instanceof Element)
                        for (const button of [node, ...node.querySelectorAll('[data-auto-press]')])
                            if (button.matches('[data-auto-press]')) watch(button);
    }).observe(document.body, { childList: true, subtree: true, attributes: true, attributeFilter: ['disabled', 'data-auto-press'] });
})();
