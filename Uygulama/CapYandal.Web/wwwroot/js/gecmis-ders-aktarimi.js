"use strict";
// Toplu aktarım — satırlar aynı dönem için tek komuttur; hata veya belirsizlikte kendiliğinden gönderilmez.
document.querySelectorAll(".gecmis-aktarim").forEach(section => {
    const form = section.querySelector("form"), period = form.elements.DonemId;
    const rows = form.querySelector("tbody"), add = form.querySelector(".gecmis-satir-ekle");
    const send = form.querySelector('[type="submit"]'), message = form.querySelector('[role="alert"]');
    const csvFile = form.querySelector('.gecmis-csv-dosya'), csvSample = form.querySelector('.gecmis-csv-ornek');
    const csvConfirm = form.querySelector('.gecmis-csv-onay'), csvApply = form.querySelector('.gecmis-csv-uygula');
    const csvCancel = form.querySelector('.gecmis-csv-vazgec'), csvResult = form.querySelector('.gecmis-csv-sonuc');
    let options = null, loading = false, busy = false, pendingCsvRows = null;
    const setCsvFeedback = (items, isError = false) => {
        if (!csvResult) return;
        csvResult.setAttribute("role", isError ? "alert" : "status");
        csvResult.classList.toggle("is-error", isError);
        if (!items || items.length === 0) { csvResult.replaceChildren(); return; }
        if (items.length === 1) {
            const p = document.createElement("p"); p.textContent = items[0];
            csvResult.replaceChildren(p); return;
        }
        const ul = document.createElement("ul");
        items.forEach(t => { const li = document.createElement("li"); li.textContent = t; ul.append(li); });
        csvResult.replaceChildren(ul);
    };
    const clearPendingCsv = () => { pendingCsvRows = null; if (csvConfirm) csvConfirm.hidden = true; };
    const taslakDoluMu = () => {
        const list = [...rows.querySelectorAll("tr")];
        if (list.length > 1) return true;
        return list.some(r => {
            const ders = r.querySelector('[data-field="DersId"]')?.value ?? "";
            const not = r.querySelector('[data-field="Not"]')?.value ?? "";
            const sayi = r.querySelector('[data-field="SayisalNot"]')?.value ?? "";
            const durum = r.querySelector('[data-field="Durum"]')?.value ?? "2";
            const gecilen = r.querySelector('[data-field="GecilenDonemId"]')?.value ?? "";
            return ders !== "" || not !== "" || sayi !== "" || durum !== "2" || gecilen !== "";
        });
    };
    const applyCsvRows = parsedRows => {
        rows.replaceChildren();
        parsedRows.forEach(item => {
            const row = createRow();
            if (!row) return;
            row.querySelector('[data-field="DersId"]').value = item.dersId;
            row.querySelector('[data-field="SayisalNot"]').value = item.sayisalNot;
            row.querySelector('[data-field="Not"]').value = item.not;
            const state = row.querySelector('[data-field="Durum"]');
            state.value = item.durum;
            state.dispatchEvent(new Event("change"));
            if (item.durum === "3" && item.gecilenDonemId) {
                row.querySelector('[data-field="GecilenDonemId"]').value = item.gecilenDonemId;
            }
        });
        reindex();
        clearPendingCsv();
        setCsvFeedback([`${parsedRows.length} satır önizlemeye alındı (henüz kaydedilmedi). Kaydetmek için kaynak/dayanak girip "Geçmiş kayıtları aktar" düğmesine basın.`], false);
    };
    const fill = (select, values, label) => {
        select.replaceChildren(new Option(label, ""));
        values.forEach(item => select.add(new Option(item.ad, item.id)));
    };
    const reindex = () => rows.querySelectorAll("tr").forEach((row, index) => {
        row.querySelectorAll("[data-field]").forEach(field => { field.name = `Satirlar[${index}].${field.dataset.field}`; });
    });
    const createRow = () => {
        if (!options || busy || rows.children.length >= 100) return;
        const row = section.querySelector("template").content.firstElementChild.cloneNode(true);
        fill(row.querySelector('[data-field="DersId"]'), options.dersler.map(x => ({ id: x.id, ad: `${x.kod} — ${x.ad}` })), "Ders seçin");
        const state = row.querySelector('[data-field="Durum"]'), passed = row.querySelector('[data-field="GecilenDonemId"]');
        const note = row.querySelector('[data-field="Not"]'), numeric = row.querySelector('[data-field="SayisalNot"]');
        fill(passed, options.donemler, "Geçilen dönem seçin");
        state.addEventListener("change", () => {
            const exempt = state.value === "5";
            passed.disabled = state.value !== "3"; passed.required = !passed.disabled; if (passed.disabled) passed.value = "";
            if (exempt && !note.value) note.value = "M";
        });
        note.addEventListener("change", () => {
            if (note.value === "M") { state.value = "5"; state.dispatchEvent(new Event("change")); }
        });
        row.querySelector("button").addEventListener("click", () => { if (!busy) { row.remove(); reindex(); } });
        rows.append(row); reindex();
        return row;
    };
    period.addEventListener("change", () => {
        form.elements.DonemSurum.value = options?.donemler.find(x => x.id === period.value)?.surum ?? "";
    });
    async function loadOptions() {
        if (options || loading) return;
        loading = true;
        try {
            const preparation = new FormData(); preparation.set('programId', form.elements.ProgramId.value);
            preparation.set('__RequestVerificationToken', form.querySelector('[name=__RequestVerificationToken]').value);
            const prepared = await fetch(section.dataset.prepareUrl, { method: 'POST', credentials: 'same-origin', body: preparation });
            if (!prepared.ok || prepared.redirected) { message.textContent = [400,409,503].includes(prepared.status) ? await prepared.text() : 'Dönem hazırlama yetkisi doğrulanamadı.'; return; }
            const response = await fetch(section.dataset.optionsUrl, { credentials: "same-origin" });
            if (!response.ok || response.redirected) throw new Error();
            options = await response.json();
            form.elements.ProgramSurum.value = options.programSurum; form.elements.SablonSurum.value = options.sablonSurum;
            fill(period, options.donemler, "Eklemek istediğiniz geçmiş dönemi seçin");
            const available = options.donemler.length > 0 && options.dersler.length > 0;
            form.classList.toggle("import-unavailable", !available);
            period.disabled = !available; add.disabled = !available; send.disabled = !available;
            if (csvFile) csvFile.disabled = !available;
            if (csvSample) csvSample.disabled = !available;
            if (available) createRow(); else message.textContent = "Aktarılabilecek geçmiş bir dönem bulunmamaktadır (Tüm dönemler aktarılmış veya yeni kayıtlı öğrenci).";
        } catch { message.textContent = "Yetki, müfredat veya dönem seçenekleri doğrulanamadı. Sayfayı yenileyin."; }
        finally { loading = false; }
    }
    const opener = section.querySelector('.history-import-open'), panel = section.querySelector('.history-import-body');
    opener.addEventListener('click', () => { panel.hidden = false; opener.setAttribute('aria-expanded', 'true'); void loadOptions(); });
    section.querySelector('.history-import-close').addEventListener('click', () => { panel.hidden = true; opener.setAttribute('aria-expanded', 'false'); opener.focus(); });
    add.addEventListener("click", createRow);
    csvSample?.addEventListener("click", () => {
        if (!options || !window.CapYandalGecmisCsv) return;
        const content = window.CapYandalGecmisCsv.ornekCsvIcerigi(options, period.value);
        const blob = new Blob([content], { type: "text/csv;charset=utf-8;" });
        const url = URL.createObjectURL(blob);
        const link = document.createElement("a");
        link.href = url; link.download = "gecmis-ders-ornek.csv";
        document.body.append(link); link.click(); link.remove();
        setTimeout(() => URL.revokeObjectURL(url), 1000);
    });
    csvApply?.addEventListener("click", () => {
        if (!busy && pendingCsvRows) applyCsvRows(pendingCsvRows);
    });
    csvCancel?.addEventListener("click", () => {
        clearPendingCsv();
        if (csvFile) csvFile.value = "";
        setCsvFeedback(["CSV önizlemesi iptal edildi; mevcut taslak korundu."], false);
    });
    csvFile?.addEventListener("change", async () => {
        clearPendingCsv();
        const file = csvFile.files?.[0];
        if (!file) return;
        if (!options || !window.CapYandalGecmisCsv) { csvFile.value = ""; return; }
        if (!period.value) {
            setCsvFeedback(["Önce eklemek istediğiniz geçmiş dönemi seçin."], true);
            csvFile.value = ""; return;
        }
        if (file.size > window.CapYandalGecmisCsv.MAX_BYTES) {
            setCsvFeedback([`CSV dosyası en fazla ${window.CapYandalGecmisCsv.MAX_BYTES} bayt olabilir.`], true);
            csvFile.value = ""; return;
        }
        try {
            const bytes = await file.arrayBuffer();
            const result = window.CapYandalGecmisCsv.cozumle(bytes, options, period.value);
            if (!result.ok) {
                setCsvFeedback(result.hatalar, true);
                csvFile.value = ""; return;
            }
            if (taslakDoluMu()) {
                pendingCsvRows = result.satirlar;
                if (csvConfirm) csvConfirm.hidden = false;
                setCsvFeedback([`${result.satirlar.length} geçerli satır okundu. Devam etmek için mevcut taslağın üzerine yazmayı onaylayın.`], false);
            } else {
                applyCsvRows(result.satirlar);
            }
        } catch {
            setCsvFeedback(["CSV dosyası okunamadı."], true);
        } finally {
            csvFile.value = "";
        }
    });
    const reason = form.elements.Gerekce;
    reason.addEventListener("input", () => { reason.style.height = "auto"; reason.style.height = `${reason.scrollHeight}px`; });
    form.addEventListener("submit", async event => {
        event.preventDefault();
        if (busy || !options || !form.reportValidity()) return;
        if (!rows.children.length) { message.textContent = "En az bir ders satırı ekleyin."; return; }
        const data = new FormData(form); busy = true; send.disabled = true; add.disabled = true; message.textContent = "";
        try {
            const response = await fetch(form.action, { method: "POST", credentials: "same-origin", body: data });
            if (response.ok && !response.redirected) { window.location.reload(); return; }
            message.textContent = [400, 409, 503].includes(response.status) ? await response.text() : "Oturum veya aktarım yetkisi doğrulanamadı.";
        } catch { message.textContent = "Sonuç doğrulanamadı. Tekrar göndermeden önce dönem kayıtlarını kontrol edin."; }
        finally { busy = false; send.disabled = false; add.disabled = false; }
    });
});
