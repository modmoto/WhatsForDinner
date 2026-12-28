// PDFs are shown on a layer of our own (PDF.js), the same everywhere: the installed app on iOS would open one in its
// only window, without a way back. "Teilen" offers printing and saving, "Speichern" where files cannot be shared.
(() => {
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
        const onKey = e => { if (e.key === 'Escape') history.back(); };
        const close = () => {
            document.removeEventListener('keydown', onKey);
            abort.abort();
            loading?.destroy();
            layer.remove();
            document.documentElement.classList.remove('pdf-open');
            window.removeEventListener('popstate', close);
        };
        // an entry of its own, so that "back" of the browser or phone closes only the PDF
        history.pushState(history.state, '');
        back.addEventListener('click', () => history.back());
        document.addEventListener('keydown', onKey);
        window.addEventListener('popstate', close);
        document.documentElement.classList.add('pdf-open');
        document.body.append(layer);
        back.focus();

        try {
            const response = await fetch(url, { signal: abort.signal });
            if (!response.ok) throw new Error(`PDF: ${response.status}`);
            const data = await response.arrayBuffer();

            const file = new File([data], fileName(response), { type: 'application/pdf' });
            if (navigator.canShare?.({ files: [file] })) {
                share.hidden = false;
                // AbortError: the user closed the share sheet
                share.addEventListener('click', () => navigator.share({ files: [file] })
                    .catch(e => { if (e.name !== 'AbortError') share.textContent = 'Teilen ging nicht'; }));
            } else {
                const address = URL.createObjectURL(file);
                abort.signal.addEventListener('abort', () => URL.revokeObjectURL(address));
                bar.append(element('a', { className: 'button', textContent: 'Speichern', href: address, download: file.name }));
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
        // with a modifier key the browser opens it in a tab or saves it, as asked
        if (!link || event.ctrlKey || event.metaKey || event.shiftKey || event.altKey) return;
        event.preventDefault();
        show(link.href);
    }, true);
})();
