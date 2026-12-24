// Subscribing this device to reminders. Safari asks for permission only right after a tap.
window.app = window.app || {};

window.app.push = (() => {
    const supported = () => 'serviceWorker' in navigator && 'PushManager' in window && 'Notification' in window;

    const subscription = async () => {
        const registration = supported() ? await navigator.serviceWorker.getRegistration() : null;
        return registration ? registration.pushManager.getSubscription() : null;
    };

    const dto = sub => {
        const { endpoint, keys } = sub.toJSON();
        return { endpoint, p256dh: keys.p256dh, auth: keys.auth };
    };

    const base64Url = buffer => btoa(String.fromCharCode(...new Uint8Array(buffer)))
        .replace(/\+/g, '-').replace(/\//g, '_').replace(/=+$/, '');

    const bytes = key => Uint8Array.from(atob(key.replace(/-/g, '+').replace(/_/g, '/')), c => c.charCodeAt(0));

    return {
        supported,
        current: async () => {
            const sub = await subscription();
            return sub && Notification.permission === 'granted' ? dto(sub) : null;
        },
        // null: the user did not allow notifications
        subscribe: async key => {
            if (await Notification.requestPermission() !== 'granted') return null;
            const registration = await navigator.serviceWorker.ready;
            let sub = await registration.pushManager.getSubscription();
            // one made for another key of the server would never get anything
            if (sub && base64Url(sub.options.applicationServerKey) !== key.replace(/=+$/, '')) {
                await sub.unsubscribe();
                sub = null;
            }
            sub ??= await registration.pushManager.subscribe({ userVisibleOnly: true, applicationServerKey: bytes(key) });
            return dto(sub);
        },
        // the address that no longer gets anything, null if there was none
        unsubscribe: async () => {
            const sub = await subscription();
            if (!sub) return null;
            await sub.unsubscribe();
            return sub.endpoint;
        },
    };
})();
