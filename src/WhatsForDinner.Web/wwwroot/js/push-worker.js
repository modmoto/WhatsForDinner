// Shows the reminders of the server. It sends codes only, the texts are here.
const reminderTexts = {
    NewWeek: week => ['Die nächste Woche ist offen', `Such die Rezepte für KW ${week} aus.`],
    Pending: week => [`Rezepte für KW ${week} fehlen noch`, 'Noch hat niemand reingeschaut. Such die Gerichte aus.'],
};

self.addEventListener('push', event => {
    const { kind, week } = event.data?.json() ?? {};
    const [title, body] = (reminderTexts[kind] ?? reminderTexts.Pending)(week);
    event.waitUntil(self.registration.showNotification(title, {
        body,
        icon: 'icon-192.png',
        tag: 'week-reminder',
        data: { url: `./?week=${week}` },
    }));
});

self.addEventListener('notificationclick', event => {
    event.notification.close();
    const url = new URL(event.notification.data.url, self.registration.scope).href;
    event.waitUntil((async () => {
        const [open] = await self.clients.matchAll({ type: 'window', includeUncontrolled: true });
        try {
            if (open) return await (await open.focus()).navigate(url);
        } catch { /* a window this worker does not control: open another one */ }
        return self.clients.openWindow(url);
    })());
});
