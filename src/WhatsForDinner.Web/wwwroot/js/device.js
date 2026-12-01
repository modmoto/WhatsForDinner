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
