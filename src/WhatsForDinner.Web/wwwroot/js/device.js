// Small browser helpers Blazor cannot do on its own.
window.app = window.app || {};

window.app.online = () => navigator.onLine;

// whether a server answers at all (the content is not read)
window.app.reachable = async url => {
    try {
        await fetch(`${url}/.well-known/openid-configuration`, { mode: 'no-cors', cache: 'no-store', signal: AbortSignal.timeout(3000) });
        return true;
    } catch {
        return false;
    }
};

// Copying, sharing and calling the shortcut run in the click itself: Safari allows them only right after a tap, and a
// way through .NET could lose that. The button holds the text, [data-action-status] on the page shows how it went.
(() => {
    if (!navigator.share) document.documentElement.classList.add('no-share');

    let timer;
    const say = text => {
        const status = document.querySelector('[data-action-status]');
        if (!status) return;
        status.textContent = text;
        clearTimeout(timer);
        timer = setTimeout(() => status.textContent = '', 4000);
    };
    const failed = () => say('Kopieren ging nicht.');

    // capture: before Blazor handles the click and renders the button with other text
    document.addEventListener('click', event => {
        const button = event.target.closest('[data-note-text]');
        if (!button || button.disabled) return;
        const { noteShortcut, noteText } = button.dataset;
        location.href = 'shortcuts://run-shortcut?name=' + encodeURIComponent(noteShortcut)
            + '&input=text&text=' + encodeURIComponent(noteText);
    }, true);

    document.addEventListener('click', event => {
        const button = event.target.closest('[data-copy-text], [data-share-text]');
        if (!button) return;
        const { copyText, shareText } = button.dataset;
        if (copyText !== undefined) {
            if (navigator.clipboard) navigator.clipboard.writeText(copyText).then(() => say('Kopiert.'), failed);
            else failed();
        } else {
            // AbortError: the user closed the share sheet
            navigator.share({ text: shareText }).catch(e => { if (e.name !== 'AbortError') say('Teilen ging nicht.'); });
        }
    });
})();
