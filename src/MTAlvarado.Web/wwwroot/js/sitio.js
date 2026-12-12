// Sistema de gestión MTAlvarado — comportamiento común de la interfaz (JavaScript sin dependencias)
(function () {
    "use strict";

    // Menú lateral en pantallas pequeñas (desde 360 px)
    const toggle = document.querySelector(".menu-toggle");
    const menu = document.getElementById("menu-lateral");
    if (toggle && menu) {
        toggle.addEventListener("click", () => {
            const abierto = menu.classList.toggle("abierto");
            toggle.setAttribute("aria-expanded", abierto ? "true" : "false");
            toggle.setAttribute("aria-label", abierto ? "Cerrar menú" : "Abrir menú");
        });
    }

    // Indicador de conexión (HU-043)
    const indicador = document.getElementById("estado-conexion");
    function pintarConexion() {
        if (!indicador) return;
        if (navigator.onLine) { indicador.textContent = ""; indicador.classList.remove("sin-red"); }
        else { indicador.textContent = "Sin conexión"; indicador.classList.add("sin-red"); }
    }
    window.addEventListener("online", pintarConexion);
    window.addEventListener("offline", pintarConexion);
    pintarConexion();

    // HU-043 esc. 3: sin conexión no se envían operaciones al servidor (aprobar pagos, emitir facturas...)
    // Confirmación de acciones críticas (aprobar pagos, emitir facturas, cerrar proyectos...)
    document.addEventListener("submit", (e) => {
        const form = e.target;
        if (!navigator.onLine && (form.method || "").toLowerCase() === "post") {
            e.preventDefault();
            let aviso = form.querySelector(".aviso-sin-red");
            if (!aviso) {
                aviso = document.createElement("p");
                aviso.className = "alerta alerta-aviso aviso-sin-red";
                aviso.setAttribute("role", "alert");
                form.appendChild(aviso);
            }
            aviso.textContent = "Sin conexión: esta operación requiere el servidor. Para reportes de campo use la captura sin conexión.";
            return;
        }
        const msg = form.getAttribute("data-confirmar");
        if (msg && !window.confirm(msg)) e.preventDefault();
    });

    const colones = (n) => "₡" + n.toLocaleString("es-CR", { minimumFractionDigits: 2, maximumFractionDigits: 2 });
    window.mtaColones = colones;

    // HU-014: cálculo en vivo de horas (admite cruce de medianoche, sin descuento automático)
    const ent = document.querySelector("[data-hora-entrada]");
    const sal = document.querySelector("[data-hora-salida]");
    const salidaHoras = document.getElementById("calculo-horas");
    function calcularHoras() {
        if (!ent || !sal || !salidaHoras) return;
        const a = new Date(ent.value), b = new Date(sal.value);
        if (isNaN(a) || isNaN(b)) { salidaHoras.textContent = "Complete entrada y salida."; return; }
        if (b <= a) { salidaHoras.textContent = "La salida debe ser posterior a la entrada."; salidaHoras.classList.add("text-danger"); return; }
        salidaHoras.classList.remove("text-danger");
        const horas = Math.round(((b - a) / 3600000) * 100) / 100;
        salidaHoras.textContent = "Horas laborales del reporte: " + horas.toLocaleString("es-CR") + " h" + (a.toDateString() !== b.toDateString() ? " (cruza la medianoche)" : "");
    }
    [ent, sal].forEach((x) => x && x.addEventListener("input", calcularHoras));
    calcularHoras();

    // HU-014: kilometraje de control (no genera cargo de transporte)
    const kmI = document.querySelector("[data-km-inicial]");
    const kmF = document.querySelector("[data-km-final]");
    const salidaKm = document.getElementById("calculo-km");
    function calcularKm() {
        if (!kmI || !kmF || !salidaKm) return;
        const i = parseFloat(kmI.value), f = parseFloat(kmF.value);
        salidaKm.textContent = isNaN(i) || isNaN(f) ? "" : (f < i ? "El kilometraje final no puede ser menor que el inicial." : "Distancia de control: " + (f - i) + " km (no se convierte en cargo de transporte).");
    }
    [kmI, kmF].forEach((x) => x && x.addEventListener("input", calcularKm));
    calcularKm();

    // HU-008 / HU-023: material + envío (el envío se cobra una sola vez, sin regreso)
    const mat = document.querySelector("[data-material]");
    const cant = document.querySelector("[data-cantidad]");
    const km = document.querySelector("[data-km-facturable]");
    const salidaMat = document.getElementById("calculo-material");
    function calcularMaterial() {
        if (!mat || !cant || !km || !salidaMat) return;
        const precio = parseFloat(mat.selectedOptions[0]?.dataset.precio || "0");
        const tarifa = parseFloat(salidaMat.dataset.tarifaKm || "0");
        const c = parseFloat(cant.value) || 0, d = parseFloat(km.value) || 0;
        if (c < 0 || d < 0) { salidaMat.textContent = "La cantidad y la distancia no pueden ser negativas."; return; }
        const m = c * precio, e = d * tarifa;
        salidaMat.innerHTML = "Material: " + colones(m) + " · Envío: " + colones(e) + " · <strong>Total antes de impuestos: " + colones(m + e) + "</strong>";
    }
    [mat, cant, km].forEach((x) => x && x.addEventListener("input", calcularMaterial));
    calcularMaterial();

    // Total de facturación según conceptos seleccionados (HU-027)
    const checks = document.querySelectorAll("[data-concepto]");
    const salidaFac = document.getElementById("calculo-factura");
    function calcularFactura() {
        if (!salidaFac) return;
        let sub = 0;
        checks.forEach((c) => { if (c.checked) sub += parseFloat(c.dataset.monto); });
        const iva = Math.round(sub * parseFloat(salidaFac.dataset.iva) ) / 100;
        salidaFac.innerHTML = "Subtotal: " + colones(sub) + " · IVA: " + colones(iva) + " · <strong>Total: " + colones(sub + iva) + "</strong>";
    }
    checks.forEach((c) => c.addEventListener("change", calcularFactura));
    calcularFactura();

    // Service worker para la captura sin conexión (HU-043)
    if ("serviceWorker" in navigator && document.body.classList.contains("app")) {
        navigator.serviceWorker.register("/sw.js").catch(() => { /* navegador sin soporte */ });
    }
})();
