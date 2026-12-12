// Service worker: guarda la pantalla de captura sin conexión y los recursos estáticos (HU-043)
const CACHE = "mtalvarado-v1";
const BASICOS = ["/SinConexion", "/css/sitio.css", "/js/sitio.js", "/js/sinconexion.js", "/img/logo.svg", "/manifest.webmanifest"];

self.addEventListener("install", (e) => {
    e.waitUntil(caches.open(CACHE).then((c) => Promise.all(BASICOS.map((u) => c.add(new Request(u, { credentials: "same-origin" })).catch(() => null)))));
    self.skipWaiting();
});
self.addEventListener("activate", (e) => {
    e.waitUntil(caches.keys().then((ks) => Promise.all(ks.filter((k) => k !== CACHE).map((k) => caches.delete(k)))));
    self.clients.claim();
});
self.addEventListener("fetch", (e) => {
    const req = e.request;
    if (req.method !== "GET" || new URL(req.url).origin !== location.origin) return;
    const url = new URL(req.url);
    // Recursos estáticos: primero caché
    if (/\.(css|js|svg|webmanifest)$/.test(url.pathname)) {
        e.respondWith(caches.match(req, { ignoreSearch: true }).then((r) => r || fetch(req)));
        return;
    }
    // Navegación: primero red; sin red, la pantalla de captura guardada
    if (req.mode === "navigate") {
        e.respondWith(
            fetch(req).then((r) => {
                if (url.pathname.toLowerCase() === "/sinconexion" && r.ok) {
                    const copia = r.clone();
                    caches.open(CACHE).then((c) => c.put("/SinConexion", copia));
                }
                return r;
            }).catch(() => caches.match("/SinConexion"))
        );
    }
});
