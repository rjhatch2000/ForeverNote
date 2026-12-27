// Runs in the website, after Readability.js, and gives the popup what can be saved. It doesn't change the page.
(() => {
    const SMALLEST_IMAGE = 64;
    // What has to be around a part of it to keep its meaning
    const PARENTS = 'ul, ol, li, table, thead, tbody, tfoot, tr, pre, blockquote, h1, h2, h3, h4, h5, h6, a, b, strong, i, em, code';

    // Icons and the like
    const small = new Set([...document.images]
        .filter(x => x.complete && x.naturalWidth && Math.min(x.naturalWidth, x.naturalHeight) < SMALLEST_IMAGE)
        .map(x => x.currentSrc || x.src));

    function getImages(images) {
        const found = new Map();
        for (const image of images) {
            const url = image.currentSrc || image.src;
            if (/^(https?:|data:image\/)/.test(url) && !small.has(url) && !found.has(url))
                found.set(url, { url, title: image.alt.trim() });
        }
        return [...found.values()];
    }

    function getSelected() {
        const selection = getSelection();
        if (!selection.rangeCount || selection.isCollapsed)
            return null;

        const html = document.createElement('div');
        const images = [];
        for (let i = 0; i < selection.rangeCount; i++) {
            const range = selection.getRangeAt(i);
            let content = range.cloneContents();
            const common = range.commonAncestorContainer;
            for (let x = common.nodeType === Node.ELEMENT_NODE ? common : common.parentElement; x && x !== document.body; x = x.parentElement) {
                if (x.matches(PARENTS)) {
                    const parent = x.cloneNode(false);
                    parent.append(content);
                    content = parent;
                }
            }
            html.append(content);
            images.push(...[...document.images].filter(x => range.intersectsNode(x)));
        }
        for (const link of html.querySelectorAll('a[href]'))
            link.setAttribute('href', link.href);
        const found = getImages(images);
        return html.textContent.trim() || found.length ? { html: html.innerHTML, images: found } : null;
    }

    function getArticle() {
        try {
            const article = new Readability(document.cloneNode(true)).parse();
            if (!article?.textContent?.trim())
                return null;
            const content = new DOMParser().parseFromString(article.content, 'text/html');
            return { html: article.content, title: article.title, images: getImages(content.images) };
        } catch (error) {
            console.warn('ForeverNote: no article found', error);
            return null;
        }
    }

    return { title: document.title, selection: getSelected(), article: getArticle() };
})();
