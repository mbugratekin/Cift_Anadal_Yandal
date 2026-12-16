for (const form of document.querySelectorAll("form[data-protokol-form]")) {
    form.addEventListener("submit", async event => {
        event.preventDefault();
        const result = form.querySelector("[data-protokol-sonuc]");
        const button = form.querySelector("button[type=submit]");
        const data = new FormData(form);
        const retry = "Kayıt doğrulanamadı. Önce kayıt durumunu kontrol edin. Formdaki bilgiler korunuyor.";
        if (button.disabled) return;
        button.disabled = true;
        result.hidden = true;
        try {
            const response = await fetch(form.action, { method: "POST", body: data, headers: { Accept: "application/json" } });
            const answer = response.headers.get("content-type")?.includes("application/json") ? await response.json() : null;
            if (response.ok && answer?.adres) {
                window.location.assign(answer.adres);
                return;
            }
            result.textContent = answer?.mesaj ?? retry;
        } catch {
            result.textContent = retry;
        } finally {
            button.disabled = false;
            if (result.textContent) result.hidden = false;
        }
    });
}
