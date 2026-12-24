// In development always fetch from the network: caching would hide changes on the first reload.
self.addEventListener('fetch', () => { });
self.importScripts('./js/push-worker.js');
