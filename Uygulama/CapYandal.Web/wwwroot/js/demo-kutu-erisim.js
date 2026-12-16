const form = document.getElementById("demo-kutu-erisim");
const kod = window.location.hash.slice(1);
if (form && kod) {
    window.history.replaceState(null, "", window.location.pathname + window.location.search);
    if (/^\d{9}\.[A-Za-z0-9_-]{43}$/.test(kod)) {
        form.elements.namedItem("kod").value = kod;
        form.requestSubmit();
    }
}
