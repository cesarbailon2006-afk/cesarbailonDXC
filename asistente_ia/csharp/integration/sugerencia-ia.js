// wwwroot/js/sugerencia-ia.js
//
// Maneja los botones de las tarjetas de sugerencia IA:
//   - Aplicar sugerencia (POST al controller, marca aplicado)
//   - Editar manualmente (abre el modal de edicion existente)
//   - Ignorar (manda feedback sin cambiar el valor)
//   - Usar una alternativa (mismo flujo que Aplicar con otro valor)
//
// Se engancha automaticamente a todas las .ia-card al cargar el DOM.

(function () {
    "use strict";

    function leerToken() {
        const el = document.querySelector('input[name="__RequestVerificationToken"]');
        return el ? el.value : "";
    }

    async function aplicar(card, valorNuevo) {
        const payload = {
            IdSolicitud:    parseInt(card.dataset.idsolicitud, 10),
            IdDetalle:      card.dataset.iddetalle ? parseInt(card.dataset.iddetalle, 10) : null,
            Campo:          card.dataset.campo,
            CodigoRegla:    card.dataset.regla,
            ValorAnterior:  card.dataset.valoractual,
            ValorSugerido:  card.dataset.valorsugerido || "",
            ValorNuevo:     valorNuevo,
            MetodoIA:       card.dataset.metodo || null,
            ConfianzaIA:    card.dataset.confianza ? parseFloat(card.dataset.confianza) : null,
        };

        try {
            const resp = await fetch("/SolicitudesPendientes/AplicarSugerencia", {
                method: "POST",
                headers: {
                    "Content-Type": "application/json",
                    "RequestVerificationToken": leerToken(),
                },
                body: JSON.stringify(payload),
            });
            const data = await resp.json();
            if (data.ok) {
                card.classList.add("aplicado");
            } else {
                alert("No se pudo aplicar: " + (data.mensaje || "error desconocido"));
            }
        } catch (err) {
            console.error(err);
            alert("Error de red aplicando la sugerencia.");
        }
    }

    function editarManual(card) {
        // Hook para el modal de edicion que ya existe en el proyecto.
        // Cambiar este event name al que use el modal actual.
        const evt = new CustomEvent("solicitud:editar", {
            detail: {
                idSolicitud: parseInt(card.dataset.idsolicitud, 10),
                idDetalle:   card.dataset.iddetalle ? parseInt(card.dataset.iddetalle, 10) : null,
                campo:       card.dataset.campo,
                valorActual: card.dataset.valoractual,
            },
            bubbles: true,
        });
        card.dispatchEvent(evt);
    }

    function init() {
        document.querySelectorAll(".ia-card").forEach((card) => {
            card.addEventListener("click", (e) => {
                const btn = e.target.closest("[data-action]");
                if (!btn) return;
                e.preventDefault();
                const action = btn.dataset.action;

                if (action === "aplicar") {
                    aplicar(card, card.dataset.valorsugerido);
                } else if (action === "usar-alt") {
                    aplicar(card, btn.dataset.valor);
                } else if (action === "editar") {
                    editarManual(card);
                } else if (action === "ignorar") {
                    // Feedback de ignorar — mismo endpoint pero ValorNuevo = original
                    aplicar(card, card.dataset.valoractual);
                }
            });
        });
    }

    if (document.readyState === "loading") {
        document.addEventListener("DOMContentLoaded", init);
    } else {
        init();
    }
})();
