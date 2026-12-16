(() => {
    "use strict";
    const kind = document.getElementById("Tur"), source = document.getElementById("KaynakAnaDal");
    if (!kind || !source) return;
    const options = [...source.options].filter(o => o.value), placeholder = source.options[0];
    function update() {
        const previous = source.value;
        source.replaceChildren(placeholder, ...options.filter(o => o.dataset.type === kind.value));
        source.value = [...source.options].some(o => o.value === previous) ? previous : "";
    }
    const protocol = document.getElementById("ProtokolSurumu");
    const personalPlan = document.getElementById("bireysel-plan");
    const protocolOptions = protocol ? [...protocol.options] : [];

    function updateProtocols() {
        if (!protocol || !personalPlan) return;
        const previous = protocol.value;
        const allowed = protocolOptions.filter(option =>
            !option.dataset.source || (kind.value === "1" && option.dataset.source.split("|").includes(source.value)));
        protocol.replaceChildren(...allowed);
        protocol.value = allowed.some(option => option.value === previous) ? previous : "";
        personalPlan.hidden = protocol.value !== "kisisel";
        personalPlan.open = !personalPlan.hidden;
    }

    kind.addEventListener("change", () => { update(); updateProtocols(); });
    source.addEventListener("change", updateProtocols);
    protocol?.addEventListener("change", updateProtocols);
    update();
    updateProtocols();
})();
