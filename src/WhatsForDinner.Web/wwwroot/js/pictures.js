// Loads a recipe picture again that broke off, as a weak mobile connection or a restart of the server lets happen.
(() => {
    const tries = new WeakMap();

    const again = img => {
        const { src, srcset } = img;
        if (srcset) img.srcset = srcset;
        img.src = src;
    };
    const isRecipePicture = img => img instanceof HTMLImageElement && img.getAttribute('src')?.startsWith('/api/files/');

    // errors of pictures do not bubble
    addEventListener('error', event => {
        const img = event.target;
        if (!isRecipePicture(img)) return;
        const done = tries.get(img) ?? 0;
        if (done >= 3) return;
        tries.set(img, done + 1);
        setTimeout(() => { if (img.isConnected) again(img); }, 1000 * 3 ** done);
    }, true);

    addEventListener('online', () => {
        for (const img of document.images)
            if (isRecipePicture(img) && img.complete && !img.naturalWidth) {
                tries.delete(img);
                again(img);
            }
    });
})();
