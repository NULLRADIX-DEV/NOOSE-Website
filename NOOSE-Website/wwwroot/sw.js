// push only, no fetch

self.addEventListener('install', function () { self.skipWaiting(); });
self.addEventListener('activate', function (event) { event.waitUntil(self.clients.claim()); });

// own origin only
function sameOrigin(path) {
    try {
        var url = new URL(path || '/app', self.location.origin);
        return url.origin === self.location.origin ? url.href : new URL('/app', self.location.origin).href;
    } catch (e) {
        return new URL('/app', self.location.origin).href;
    }
}

self.addEventListener('push', function (event) {
    var data = {};
    try { data = event.data ? event.data.json() : {}; } catch (e) { /* ignore */ }
    var tag = typeof data.tag === 'string' ? data.tag : undefined;
    event.waitUntil(self.registration.showNotification(typeof data.title === 'string' ? data.title : 'FIB', {
        body: typeof data.body === 'string' ? data.body : '',
        icon: '/icon-192.png',
        badge: '/icon-192.png',
        tag: tag,
        renotify: !!(tag && data.renotify),
        data: { url: sameOrigin(typeof data.url === 'string' ? data.url : null) }
    }));
});

self.addEventListener('notificationclick', function (event) {
    event.notification.close();
    var target = sameOrigin(event.notification.data && event.notification.data.url);
    event.waitUntil(self.clients.matchAll({ type: 'window', includeUncontrolled: true }).then(function (list) {
        for (var i = 0; i < list.length; i++) {
            var client = list[i];
            if (new URL(client.url).origin === self.location.origin && 'focus' in client) {
                // reuse open window
                return client.focus().then(function (focused) {
                    var win = focused || client;
                    return 'navigate' in win ? win.navigate(target).catch(function () { return self.clients.openWindow(target); }) : null;
                });
            }
        }
        return self.clients.openWindow(target);
    }));
});
