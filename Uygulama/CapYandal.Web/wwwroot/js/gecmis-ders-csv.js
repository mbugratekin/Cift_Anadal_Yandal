"use strict";
(function (root) {
    const MAX_ROWS = 100;
    const MAX_BYTES = 262144;
    const EXPECTED_HEADERS = ["derskodu", "sayisalnot", "harfnotu", "dersdurumu", "gecilendonem"];
    const VALID_GRADES = new Set(["AA", "BA", "BB", "CB", "CC", "DC", "DD", "FD", "FF", "F", "G", "K", "M"]);
    const STATE_MAP = new Map([
        ["planlandi", "1"],
        ["alindi", "2"],
        ["gecti", "3"],
        ["kaldi", "4"],
        ["muaf", "5"],
        ["cikarildi", "6"]
    ]);

    function normalizeAsciiTurkish(value) {
        return String(value ?? "")
            .trim()
            .replace(/[İIı]/g, ch => ch === "I" ? "i" : "i")
            .toLocaleLowerCase("tr-TR")
            .replace(/ç/g, "c")
            .replace(/ğ/g, "g")
            .replace(/ö/g, "o")
            .replace(/ş/g, "s")
            .replace(/ü/g, "u");
    }

    function normalizeHeader(value) {
        return normalizeAsciiTurkish(value).replace(/[\s_-]+/g, "");
    }

    function normalizePeriod(value) {
        return normalizeAsciiTurkish(value).replace(/[–—−-]+/g, "-").replace(/\s+/g, " ").trim();
    }

    function decodeUtf8(bytesOrText) {
        if (typeof bytesOrText === "string") {
            return bytesOrText.replace(/^\uFEFF/, "");
        }
        if (bytesOrText && typeof bytesOrText.byteLength === "number") {
            if (bytesOrText.byteLength > MAX_BYTES) {
                throw new RangeError(`Dosya boyutu ${MAX_BYTES} bayt sınırını aşıyor.`);
            }
            const decoder = new TextDecoder("utf-8", { fatal: true });
            return decoder.decode(bytesOrText).replace(/^\uFEFF/, "");
        }
        throw new TypeError("Geçersiz CSV içeriği.");
    }

    function detectDelimiter(headerLine) {
        const semi = (headerLine.match(/;/g) || []).length;
        const comma = (headerLine.match(/,/g) || []).length;
        return semi >= comma ? ";" : ",";
    }

    function parseRows(text, delimiter) {
        const records = [];
        let row = [];
        let field = "";
        let inQuotes = false;
        let rowStartLine = 1;
        let line = 1;

        for (let i = 0; i < text.length; i++) {
            const ch = text[i];
            if (inQuotes) {
                if (ch === "\"") {
                    if (text[i + 1] === "\"") {
                        field += "\"";
                        i++;
                    } else {
                        inQuotes = false;
                    }
                } else {
                    if (ch === "\n") line++;
                    field += ch;
                }
                continue;
            }
            if (ch === "\"") {
                if (field.length === 0) {
                    inQuotes = true;
                } else {
                    return { error: `Satır ${rowStartLine}: Tırnak işareti alan içinde beklenmedik konumda.` };
                }
            } else if (ch === delimiter) {
                row.push(field.trim());
                field = "";
            } else if (ch === "\r" || ch === "\n") {
                if (ch === "\r" && text[i + 1] === "\n") i++;
                row.push(field.trim());
                records.push({ line: rowStartLine, fields: row });
                row = [];
                field = "";
                line++;
                rowStartLine = line;
            } else {
                field += ch;
            }
        }
        if (inQuotes) {
            return { error: `Satır ${rowStartLine}: Kapanmamış tırnak işareti.` };
        }
        if (field.length > 0 || row.length > 0) {
            row.push(field.trim());
            records.push({ line: rowStartLine, fields: row });
        }
        while (records.length > 0 && records[records.length - 1].fields.length === 1 && records[records.length - 1].fields[0] === "") {
            records.pop();
        }
        return { records };
    }

    function cozumle(bytesOrText, options, selectedDonemId) {
        const hatalar = [];
        let text;
        try {
            text = decodeUtf8(bytesOrText);
        } catch (err) {
            return {
                ok: false,
                hatalar: [err instanceof RangeError ? err.message : "Dosya geçerli UTF-8 biçiminde değil."],
                satirlar: []
            };
        }

        if (!text.trim()) {
            return { ok: false, hatalar: ["CSV dosyası boş."], satirlar: [] };
        }

        const firstBreak = text.search(/\r?\n/);
        const firstLine = firstBreak === -1 ? text : text.slice(0, firstBreak);
        const delimiter = detectDelimiter(firstLine);
        const parsed = parseRows(text, delimiter);
        if (parsed.error) {
            return { ok: false, hatalar: [parsed.error], satirlar: [] };
        }

        const records = parsed.records;
        if (records.length === 0) {
            return { ok: false, hatalar: ["CSV başlık satırı bulunamadı."], satirlar: [] };
        }

        const header = records[0].fields;
        if (header.length !== EXPECTED_HEADERS.length || header.some((col, idx) => normalizeHeader(col) !== EXPECTED_HEADERS[idx])) {
            return {
                ok: false,
                hatalar: ["Satır 1: Başlık sırası 'DersKodu;SayisalNot;HarfNotu;DersDurumu;GecilenDonem' olmalıdır."],
                satirlar: []
            };
        }

        const dataRows = records.slice(1);
        if (dataRows.length === 0) {
            return { ok: false, hatalar: ["Başlık dışında en az bir ders satırı bulunmalıdır."], satirlar: [] };
        }
        if (dataRows.length > MAX_ROWS) {
            return { ok: false, hatalar: [`Satır ${dataRows[MAX_ROWS].line}: En fazla ${MAX_ROWS} ders satırı aktarılabilir (dosyada ${dataRows.length} satır var).`], satirlar: [] };
        }

        const courseByCode = new Map();
        for (const c of (options?.dersler ?? [])) {
            if (c?.kod) courseByCode.set(String(c.kod).trim().toLocaleUpperCase("tr-TR"), c);
        }

        const periodByName = new Map();
        const periodOrder = new Map();
        (options?.donemler ?? []).forEach((p, idx) => {
            if (p?.ad) periodByName.set(normalizePeriod(p.ad), p);
            if (p?.id) periodOrder.set(p.id, idx);
        });
        const selectedOrder = selectedDonemId && periodOrder.has(selectedDonemId) ? periodOrder.get(selectedDonemId) : null;

        const seenCourses = new Set();
        const satirlar = [];

        for (const rec of dataRows) {
            const ln = rec.line;
            const cols = rec.fields;
            if (cols.length === 1 && cols[0] === "") {
                hatalar.push(`Satır ${ln}: Boş satır bulunmamalıdır.`);
                continue;
            }
            if (cols.length !== 5) {
                hatalar.push(`Satır ${ln}: Sütun sayısı 5 olmalıdır (bulunan: ${cols.length}).`);
                continue;
            }

            const [rawKod, rawSayi, rawHarf, rawDurum, rawDonem] = cols;
            let rowValid = true;

            const kodKey = rawKod.trim().toLocaleUpperCase("tr-TR");
            const course = kodKey ? courseByCode.get(kodKey) : null;
            if (!kodKey) {
                hatalar.push(`Satır ${ln}: Ders kodu boş bırakılamaz.`);
                rowValid = false;
            } else if (!course) {
                hatalar.push(`Satır ${ln}: '${rawKod}' seçili program kataloğunda bulunamadı.`);
                rowValid = false;
            } else if (seenCourses.has(course.id)) {
                hatalar.push(`Satır ${ln}: '${rawKod}' dosyada birden fazla kez yer alıyor.`);
                rowValid = false;
            } else {
                seenCourses.add(course.id);
            }

            let sayisalNot = "";
            if (rawSayi !== "") {
                const normalizedNum = rawSayi.replace(",", ".");
                if (!/^\d{1,3}(\.\d{1,2})?$/.test(normalizedNum) || Number(normalizedNum) < 0 || Number(normalizedNum) > 100) {
                    hatalar.push(`Satır ${ln}: Sayısal not 0 ile 100 arasında ve en fazla 2 ondalıklı olmalıdır ('${rawSayi}').`);
                    rowValid = false;
                } else {
                    sayisalNot = normalizedNum;
                }
            }

            const harfNotu = rawHarf.trim().toLocaleUpperCase("en-US");
            if (harfNotu !== "" && !VALID_GRADES.has(harfNotu)) {
                hatalar.push(`Satır ${ln}: Geçersiz harf notu ('${rawHarf}').`);
                rowValid = false;
            }

            const durumCode = STATE_MAP.get(normalizeAsciiTurkish(rawDurum));
            if (!durumCode) {
                hatalar.push(`Satır ${ln}: Geçersiz ders durumu ('${rawDurum}'). Planlandı, Alındı, Geçti, Kaldı, Muaf veya Çıkarıldı yazın.`);
                rowValid = false;
            }

            if (durumCode && harfNotu === "M" && durumCode !== "5") {
                hatalar.push(`Satır ${ln}: M notu için ders durumu Muaf olmalıdır.`);
                rowValid = false;
            }

            let gecilenDonemId = "";
            if (durumCode === "3") {
                const matchedPeriod = periodByName.get(normalizePeriod(rawDonem));
                if (!rawDonem || !matchedPeriod) {
                    hatalar.push(`Satır ${ln}: Geçti durumunda geçilen dönem seçilebilir dönemlerden biri olmalıdır ('${rawDonem || "boş"}').`);
                    rowValid = false;
                } else if (selectedOrder !== null && periodOrder.get(matchedPeriod.id) > selectedOrder) {
                    hatalar.push(`Satır ${ln}: Geçilen dönem seçilen geçmiş dönemden önceki bir dönem olamaz ('${rawDonem}').`);
                    rowValid = false;
                } else {
                    gecilenDonemId = matchedPeriod.id;
                }
            } else if (durumCode && rawDonem !== "") {
                hatalar.push(`Satır ${ln}: Geçilen dönem yalnız Geçti durumunda girilebilir.`);
                rowValid = false;
            }

            if (rowValid && course) {
                satirlar.push({
                    dersId: course.id,
                    kod: course.kod,
                    sayisalNot,
                    not: harfNotu === "" && durumCode === "5" ? "M" : harfNotu,
                    durum: durumCode,
                    gecilenDonemId
                });
            }
        }

        if (hatalar.length > 0) {
            return { ok: false, hatalar, satirlar: [] };
        }
        return { ok: true, hatalar: [], satirlar };
    }

    function ornekCsvIcerigi(options, selectedDonemId) {
        const dersler = options?.dersler ?? [];
        const donemler = options?.donemler ?? [];
        const donemAd = (donemler.find(x => x.id === selectedDonemId) ?? donemler[0])?.ad ?? "2025–2026 Güz";
        const k1 = dersler[0]?.kod ?? "3301156";
        const k2 = dersler[1]?.kod ?? "3301256";
        const k3 = dersler[2]?.kod ?? "3301351";
        const lines = [
            "DersKodu;SayisalNot;HarfNotu;DersDurumu;GecilenDonem",
            `${k1};90;AA;Geçti;${donemAd}`,
            `${k2};35;FF;Kaldı;`,
            `${k3};;M;Muaf;`
        ];
        return "\uFEFF" + lines.join("\r\n") + "\r\n";
    }

    const api = { cozumle, ornekCsvIcerigi, MAX_ROWS, MAX_BYTES };
    if (root) root.CapYandalGecmisCsv = api;
    if (typeof module !== "undefined" && module.exports) module.exports = api;
})(typeof window !== "undefined" ? window : globalThis);
