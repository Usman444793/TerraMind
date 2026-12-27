const CACHE_NAME = 'terramind-pwa-v5';
const SHELL_ASSETS = ['/favicon.svg', '/manifest.webmanifest', '/images/hero-obsidian.jpg'];

self.addEventListener('install', (event) => {
  event.waitUntil(
    caches.open(CACHE_NAME).then((cache) => cache.addAll(SHELL_ASSETS)).catch(() => {})
  );
  self.skipWaiting();
});

self.addEventListener('activate', (event) => {
  event.waitUntil(
    caches.keys().then((keys) =>
      Promise.all(keys.filter((k) => k !== CACHE_NAME).map((k) => caches.delete(k)))
    )
  );
  self.clients.claim();
});

self.addEventListener('fetch', (event) => {
  const url = event.request.url;
  let sameOrigin;
  try {
    sameOrigin = new URL(url).origin === self.location.origin;
  } catch {
    return;
  }
  // Never intercept cross-origin requests (map tiles, fonts, external CDNs) or API/metrics endpoints
  if (!sameOrigin || event.request.method !== 'GET' || url.includes('/api/') || url.includes('/metrics')) return;

  // Network-first for HTML documents so users always receive latest compiled bundle immediately
  if (event.request.mode === 'navigate' || url.endsWith('/index.html')) {
    event.respondWith(
      fetch(event.request)
        .then((resp) => {
          const clone = resp.clone();
          caches.open(CACHE_NAME).then((c) => c.put(event.request, clone)).catch(() => {});
          return resp;
        })
        .catch(() => caches.match(event.request))
    );
    return;
  }

  // Stale-while-revalidate for immutable hashed static assets & images
  event.respondWith(
    caches.match(event.request).then((cached) => {
      const networkFetch = fetch(event.request)
        .then((resp) => {
          if (resp && resp.ok) {
            const clone = resp.clone();
            caches.open(CACHE_NAME).then((c) => c.put(event.request, clone)).catch(() => {});
          }
          return resp;
        })
        .catch(() => cached);
      return cached || networkFetch;
    })
  );
});
