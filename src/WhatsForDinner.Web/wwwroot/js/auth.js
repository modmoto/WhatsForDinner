// Stay signed in. The login library of Blazor keeps the tokens only as long as the tab lives and cannot be told
// otherwise from .NET, so its settings are completed here.
(() => {
    const prefix = 'whatsfordinner.oidc.';
    const patience = 8000;

    // the provider says so when "Stay signed in" was not ticked
    const sessionOnly = value => {
        try { return JSON.parse(value).profile?.session_only === 'true'; } catch { return false; }
    };

    // the user with the refresh token survives closing the app, unless the sign-in is for this session only
    const store = {
        get: async key => sessionStorage.getItem(prefix + key) ?? localStorage.getItem(prefix + key),
        set: async (key, value) => {
            const [keep, drop] = sessionOnly(value) ? [sessionStorage, localStorage] : [localStorage, sessionStorage];
            drop.removeItem(prefix + key);
            keep.setItem(prefix + key, value);
        },
        remove: async key => {
            sessionStorage.removeItem(prefix + key);
            localStorage.removeItem(prefix + key);
        }
    };

    const keepSignedIn = manager => {
        const renew = manager.signinSilent.bind(manager);

        const renewOrDrop = async args => {
            const user = await manager.getUser();
            try {
                return await renew(args);
            } catch (e) {
                // the provider says the sign-in is over (anything else may work next time)
                if (user?.refresh_token && e.message === 'invalid_grant') await manager.removeUser();
                throw e;
            }
        };

        // nobody waits for a dead network; an answer that still arrives is stored
        manager.signinSilent = args => {
            let timer;
            const timeout = new Promise((_, reject) => timer = setTimeout(() => reject(new Error('timeout')), patience));
            return Promise.race([renewOrDrop(args), timeout]).finally(() => clearTimeout(timer));
        };
        return manager;
    };

    const create = AuthenticationService.createUserManagerCore;
    AuthenticationService.createUserManagerCore = settings => keepSignedIn(create.call(AuthenticationService, {
        ...settings,
        userStore: store,
        // watches the provider's cookie in a hidden frame and would drop the sign-in with it; the refresh token counts
        monitorSession: false,
        revokeAccessTokenOnSignout: true // takes the refresh token along
    }));

    window.app.signInKept = () => [sessionStorage, localStorage].some(storage => Object.keys(storage)
        .filter(key => key.startsWith(prefix + 'user:'))
        .some(key => storage.getItem(key).includes('"refresh_token"')));
})();
