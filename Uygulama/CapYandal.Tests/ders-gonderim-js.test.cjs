// Gerçek gönderim betiğinin ağ/HTTP sonuçları; tarayıcı yerleşim testi değildir.
const { readFileSync } = require('node:fs');
const { join } = require('node:path');
const vm = require('node:vm');
const assert = require('node:assert/strict');
const source = readFileSync(join(__dirname, '../CapYandal.Web/wwwroot/js/ders-listesi.js'), 'utf8');

async function run(response, throws = false) {
    const handlers = {}, cell = { textContent: 'Henüz gönderilmedi' }, message = { textContent: '' };
    const row = { dataset: { dersId: 'course-1', akts: '4', kredi: '3' }, cloneNode() { return this; } };
    const tbody = { children: [row], querySelectorAll: () => [row] };
    const button = { disabled: false };
    const form = {
        dataset: { studentSubmit: 'true' }, action: '/Ders/Gonder',
        querySelector: s => s === '.course-selected' ? tbody : null,
        querySelectorAll: () => [cell], reportValidity: () => true,
        addEventListener: (name, fn) => { handlers[name] = fn; }
    };
    const block = {
        querySelector: s => ({ '.course-command': form, '.course-message': message }[s] ?? null),
        querySelectorAll: s => s === 'button' ? [button] : s.startsWith('form.course-command') ? [form] : [],
        addEventListener() {}, closest: () => null
    };
    let calls = 0, destination = null;
    vm.runInNewContext(source, {
        document: { querySelector: () => null, querySelectorAll: s => s === '.course-list-block' ? [block] : [] },
        Intl, FormData: class {}, clearTimeout() {}, setTimeout() { throw Error('Hata mesajı otomatik kaybolmamalı'); },
        fetch: async () => { calls++; if (throws) throw Error('Bağlantı kesildi'); return response; },
        window: { location: { assign: url => { destination = url; } } }
    });
    const submit = () => handlers.submit({ preventDefault() {} });
    await submit();
    return { cell, message, button, submit, calls: () => calls, destination };
}

(async () => {
    for (const status of [400, 403, 404, 409, 429]) {
        const result = await run({ status, ok: false, text: async () => 'İstek reddedildi.' });
        assert.equal(result.cell.textContent, 'Kaydedilemedi');
        assert.match(result.message.textContent, /^Kaydedilemedi\./);
        assert.equal(result.button.disabled, false);
    }
    for (const failure of [500, 503, 'network', 'unexpected-success']) {
        const result = await run({ status: failure === 'unexpected-success' ? 200 : failure, ok: failure === 'unexpected-success', text: async () => '' }, failure === 'network');
        assert.equal(result.cell.textContent, 'Gönderim doğrulanamadı');
        assert.equal(result.button.disabled, true);
        await result.submit();
        assert.equal(result.calls(), 1, 'Belirsiz işlem yeniden gönderilmemeli');
    }
    const success = await run({ ok: true, redirected: true, url: '/Panel/DersKaydi' });
    assert.equal(success.destination, '/Panel/DersKaydi');
    assert.equal(success.message.textContent, '');
    console.log('10 gönderim sonucu kontrolü başarılı.');
})().catch(error => { console.error(error); process.exitCode = 1; });
