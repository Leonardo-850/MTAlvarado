// HU-043 / HU-044 — Captura sin conexión con IndexedDB y sincronización idempotente por UUID
(function () {
    "use strict";
    const DB = "mtalvarado-campo", VERSION = 1;
    const $ = (id) => document.getElementById(id);
    const token = document.querySelector("input[name='__RequestVerificationToken']")?.value;

    function abrir() {
        return new Promise((ok, mal) => {
            const r = indexedDB.open(DB, VERSION);
            r.onupgradeneeded = () => {
                const db = r.result;
                if (!db.objectStoreNames.contains("borradores")) db.createObjectStore("borradores", { keyPath: "uuid" });
                if (!db.objectStoreNames.contains("catalogo")) db.createObjectStore("catalogo", { keyPath: "clave" });
            };
            r.onsuccess = () => ok(r.result);
            r.onerror = () => mal(r.error);
        });
    }
    async function tx(store, modo, fn) {
        const db = await abrir();
        return new Promise((ok, mal) => {
            const t = db.transaction(store, modo), s = t.objectStore(store);
            const res = fn(s);
            t.oncomplete = () => ok(res && res.result !== undefined ? res.result : res);
            t.onerror = () => mal(t.error);
        });
    }
    const todos = (store) => tx(store, "readonly", (s) => s.getAll());
    const guardar = (store, v) => tx(store, "readwrite", (s) => s.put(v));
    const borrar = (store, k) => tx(store, "readwrite", (s) => s.delete(k));
    // Fecha local de Costa Rica (toISOString usaría UTC y podría adelantar un día)
    const hoyLocal = () => { const d = new Date(); return new Date(d.getTime() - d.getTimezoneOffset() * 60000).toISOString().slice(0, 10); };
    const uuid = () => (crypto.randomUUID ? crypto.randomUUID() : "10000000-1000-4000-8000-100000000000".replace(/[018]/g, c => (c ^ crypto.getRandomValues(new Uint8Array(1))[0] & 15 >> c / 4).toString(16)));

    function llenar(select, items) {
        select.innerHTML = '<option value="">Seleccione…</option>' + items.map(i => `<option value="${i.id}">${i.texto.replace(/</g, "&lt;")}</option>`).join("");
    }

    async function cargarCatalogo() {
        const cat = (await todos("catalogo")).find(c => c.clave === "principal");
        const aviso = $("estado-catalogo");
        if (!cat) { aviso.className = "alerta alerta-aviso"; aviso.textContent = "Aún no hay datos descargados en este dispositivo. Descárguelos antes de salir al campo."; return; }
        llenar($("b-proyecto"), cat.datos.proyectos); llenar($("b-equipo"), cat.datos.equipos); llenar($("b-operador"), cat.datos.operadores);
        aviso.className = "alerta alerta-info";
        aviso.textContent = `Datos descargados el ${new Date(cat.datos.descargado).toLocaleString("es-CR")}: ${cat.datos.proyectos.length} proyectos, ${cat.datos.equipos.length} equipos asignados y ${cat.datos.operadores.length} operadores.`;
    }

    $("btn-catalogo").addEventListener("click", async () => {
        if (!navigator.onLine) { $("estado-catalogo").className = "alerta alerta-error"; $("estado-catalogo").textContent = "Se requiere conexión para descargar o actualizar los datos."; return; }
        const r = await fetch("/SinConexion/Catalogo", { credentials: "same-origin" });
        if (!r.ok) { $("estado-catalogo").textContent = "No fue posible descargar el catálogo."; return; }
        await guardar("catalogo", { clave: "principal", datos: await r.json() });
        await cargarCatalogo();
    });

    const etiquetas = { pendiente: ["Pendiente de sincronización", "pendiente"], aplicado: ["Sincronizado", "aprobado"], existente: ["Sincronizado (ya existía)", "aprobado"], conflicto: ["Conflicto", "rechazado"], rechazado: ["Rechazado", "rechazado"] };
    async function pintar() {
        const lista = (await todos("borradores")).sort((a, b) => b.creado.localeCompare(a.creado));
        const tb = $("lista-borradores");
        if (lista.length === 0) { tb.innerHTML = '<tr><td colspan="5" class="vacio">Sin borradores.</td></tr>'; return; }
        tb.innerHTML = lista.map(b => {
            const [t, c] = etiquetas[b.estado] || [b.estado, "neutro"];
            const quitar = b.estado === "aplicado" || b.estado === "existente" || b.estado === "rechazado" || b.estado === "conflicto"
                ? `<button class="btn btn-secundario btn-chico" data-quitar="${b.uuid}" type="button">Quitar del dispositivo</button>` : "";
            const ver = b.idServidor ? ` <a href="/Reportes/Detalle/${b.idServidor}">Ver en el servidor</a>` : "";
            return `<tr><td><strong>${b.datos.talonario}-${b.datos.folio}</strong></td><td>${b.datos.fecha}</td><td><span class="estado estado-${c}">${t}</span></td><td class="ayuda">${(b.mensaje || "").replace(/</g, "&lt;")}${ver}</td><td>${quitar}</td></tr>`;
        }).join("");
    }
    $("lista-borradores").addEventListener("click", async (e) => {
        const id = e.target.getAttribute("data-quitar");
        if (id && confirm("¿Quitar este borrador del dispositivo?")) { await borrar("borradores", id); pintar(); }
    });

    $("form-borrador").addEventListener("submit", async (e) => {
        e.preventDefault();
        const err = $("b-error"); err.textContent = "";
        const v = (id) => $(id).value.trim();
        if ($("b-equipo").options.length <= 1) { err.textContent = "No hay equipos descargados en el dispositivo; se requiere conexión para incorporarlos."; return; }
        const faltan = ["b-talonario", "b-folio", "b-fecha", "b-proyecto", "b-equipo", "b-operador", "b-entrada", "b-salida", "b-actividades"].filter(id => !v(id));
        if (faltan.length) { err.textContent = "Complete los campos obligatorios."; $(faltan[0]).focus(); return; }
        if (new Date(v("b-salida")) <= new Date(v("b-entrada"))) { err.textContent = "La salida debe ser posterior a la entrada."; return; }
        const borrador = {
            uuid: uuid(), creado: new Date().toISOString(), estado: "pendiente", mensaje: "Guardado en el dispositivo",
            datos: {
                talonario: v("b-talonario"), folio: v("b-folio"), fecha: v("b-fecha"), proyectoId: +v("b-proyecto"), equipoId: +v("b-equipo"), operadorId: +v("b-operador"),
                sitio: v("b-sitio"), entrada: v("b-entrada"), salida: v("b-salida"), kmInicial: v("b-kmi") ? +v("b-kmi") : null, kmFinal: v("b-kmf") ? +v("b-kmf") : null, actividades: v("b-actividades")
            }
        };
        await guardar("borradores", borrador);
        e.target.reset(); $("b-talonario").value = "A"; $("b-fecha").value = hoyLocal();
        await pintar();
        $("estado-catalogo").className = "alerta alerta-exito";
        $("estado-catalogo").textContent = `Borrador ${borrador.datos.talonario}-${borrador.datos.folio} guardado en el dispositivo y pendiente de sincronización.`;
    });

    async function sincronizar() {
        if (!navigator.onLine) { $("estado-catalogo").className = "alerta alerta-aviso"; $("estado-catalogo").textContent = "Sin conexión: los borradores se sincronizarán cuando vuelva la red."; return; }
        const pendientes = (await todos("borradores")).filter(b => b.estado === "pendiente" || b.estado === "conflicto");
        let ok = 0, otros = 0;
        for (const b of pendientes) {
            try {
                const r = await fetch("/SinConexion/Sincronizar", {
                    method: "POST", credentials: "same-origin",
                    headers: { "Content-Type": "application/json", "RequestVerificationToken": token },
                    body: JSON.stringify({ uuid: b.uuid, ...b.datos, versionBase: null })
                });
                if (r.redirected || r.status === 401 || r.status === 403) { b.estado = "conflicto"; b.mensaje = "La sesión expiró o la cuenta perdió permisos. El borrador se conserva."; otros++; }
                else {
                    const res = await r.json();
                    b.estado = res.resultado; b.mensaje = res.mensaje; b.idServidor = res.id;
                    (res.resultado === "aplicado" || res.resultado === "existente") ? ok++ : otros++;
                }
            } catch {
                b.mensaje = "Envío interrumpido; se reintentará con el mismo identificador."; otros++;
            }
            await guardar("borradores", b);
        }
        await pintar();
        $("estado-catalogo").className = otros ? "alerta alerta-aviso" : "alerta alerta-exito";
        $("estado-catalogo").textContent = pendientes.length === 0 ? "No hay borradores pendientes." : `Sincronización terminada: ${ok} registrado(s), ${otros} con conflicto o rechazo (se conservan en el dispositivo).`;
    }
    $("btn-sincronizar").addEventListener("click", sincronizar);
    window.addEventListener("online", sincronizar);

    $("b-fecha").value = hoyLocal();
    cargarCatalogo().then(pintar);
})();
