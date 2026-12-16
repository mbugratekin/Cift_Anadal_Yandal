"use strict";
document.querySelectorAll('.quota-table select[name="Bicim"]').forEach(select => {
    function update() {
        const row = select.closest("tr");
        for (const name of ["Ortak", "Cap", "YanDal"]) {
            const input = select.form.elements.namedItem(name);
            const enabled = select.value === (name === "Ortak" ? "ortak" : "ayri");
            input.disabled = !enabled;
            input.required = enabled;
            input.closest("label").hidden = !enabled;
            if (name !== "Ortak") {
                const cell = input.closest("td");
                cell.querySelector(".quota-none").hidden = select.value !== "sinirsiz";
                cell.querySelector(".quota-separator").hidden = select.value === "ortak";
            }
        }
    }
    select.addEventListener("change", update);
    update();
});
