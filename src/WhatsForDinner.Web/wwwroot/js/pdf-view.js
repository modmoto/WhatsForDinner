// The installed app on iOS opens a PDF in its only window, without a way back. There it is shown on a layer of
// our own instead (PDF.js), with "Zurück" and the share sheet for printing and saving.
(() => {
    if (!navigator.standalone) return;

    const fileName = response => {
        const header = response.headers.get('Content-Disposition') ?? '';
        const encoded = header.match(/filename\*=UTF-8''([^;]+)/i);
        if (encoded) return decodeURIComponent(encoded[1]);
        return header.match(/filename="?([^";]+)/i)?.[1] ?? 'Rezept.pdf';
    };

    const element = (tag, properties) => Object.assign(document.createElement(tag), properties);

    async function show(url) {
        const layer = element('div', { className: 'pdf-view' });
        const back = element('button', { type: 'button', textContent: 'Zurück' });
        const share = element('button', { type: 'button', textContent: 'Teilen', hidden: true });
        const bar = element('div', { className: 'pdf-bar' });
        const status = element('p', { textContent: 'Lädt …', role: 'status' });
        bar.append(back, share);
        layer.append(bar, status);

        const abort = new AbortController();
        let loading;
        const close = () => {
            abort.abort();
            loading?.destroy();
            layer.remove();
            document.documentElement.classList.remove('pdf-open');
            window.removeEventListener('popstate', close);
        };
        back.addEventListener('click', close);
        window.addEventListener('popstate', close);
        document.documentElement.classList.add('pdf-open');
        document.body.append(layer);

        try {
            const response = await fetch(url, { signal: abort.signal });
            if (!response.ok) throw new Error(`PDF: ${response.status}`);
            const data = await response.arrayBuffer();

            const file = new File([data], fileName(response), { type: 'application/pdf' });
            if (navigator.canShare?.({ files: [file] })) {
                share.hidden = false;
                // AbortError: the user closed the share sheet
                share.addEventListener('click', () => navigator.share({ files: [file] })
                    .catch(e => { if (e.name !== 'AbortError') status.textContent = 'Teilen ging nicht.'; }));
            }

            const pdfjs = await import('../lib/pdfjs/pdf.min.js');
            pdfjs.GlobalWorkerOptions.workerSrc = new URL('lib/pdfjs/pdf.worker.min.js', document.baseURI).href;
            if (abort.signal.aborted) return;
            loading = pdfjs.getDocument({ data });
            const pdf = await loading.promise;

            // sharp enough to zoom in, small enough for the canvas memory of an iPhone
            const width = Math.min(layer.clientWidth * window.devicePixelRatio * 2, 1800);
            for (let number = 1; number <= pdf.numPages && !abort.signal.aborted; number++) {
                const page = await pdf.getPage(number);
                const viewport = page.getViewport({ scale: width / page.getViewport({ scale: 1 }).width });
                const canvas = element('canvas', { width: viewport.width, height: viewport.height });
                canvas.setAttribute('aria-label', `Seite ${number} von ${pdf.numPages}`);
                layer.append(canvas);
                await page.render({ canvas, viewport }).promise;
                status.remove();
            }
        } catch (e) {
            if (abort.signal.aborted) return;
            console.error(e);
            status.textContent = 'Die PDF ließ sich nicht laden.';
            bar.after(status);
        }
    }

    document.addEventListener('click', event => {
        const link = event.target.closest('a[data-pdf]');
        if (!link) return;
        event.preventDefault();
        show(link.href);
    }, true);
})();
