// Makes what comes from a website ready for a note

const REMOVE = 'script, style, noscript, template, iframe, object, embed, svg, math, canvas, video, audio, form button, input, select, textarea, link, meta, title';
const BLOCKS = 'section, article, main, header, footer, aside, nav, figure, figcaption, details, summary, dl, dt, dd, address, center';
const ATTRIBUTES = ['href', 'colspan', 'rowspan', 'start'];
const TYPES = ['image/jpeg', 'image/png', 'image/gif', 'image/webp'];
const SMALLEST_IMAGE = 64;
const MOST_IMAGES = 30;
// The app takes 30 MB at once, and as text in the request the images are a third larger
const MOST_BYTES = 20 * 1024 * 1024;

/** The HTML without the looks and the images of the website. The app itself decides what is safe. */
export function clean(html) {
    const body = new DOMParser().parseFromString(html, 'text/html').body;
    body.querySelectorAll(REMOVE).forEach(x => x.remove());
    // The app doesn't know these, and would put their text on one line
    for (const block of body.querySelectorAll(BLOCKS)) {
        const div = body.ownerDocument.createElement('div');
        div.append(...block.childNodes);
        block.replaceWith(div);
    }
    for (const element of body.querySelectorAll('*')) {
        for (const { name } of [...element.attributes]) {
            if (!ATTRIBUTES.includes(name))
                element.removeAttribute(name);
        }
    }
    body.querySelectorAll('img, picture, source').forEach(x => x.remove());
    // What was only around an image. From the inside out, because their parents can be empty after that.
    for (const element of [...body.querySelectorAll('a, p, div, span, li, ul, ol')].reverse()) {
        if (!element.textContent.trim() && !element.querySelector('br, hr, table'))
            element.remove();
    }
    return body.innerHTML.trim();
}

export function getText(html) {
    return new DOMParser().parseFromString(html.replace(/<(\/p|\/div|\/li|\/h\d|\/td|br)/g, ' $&'), 'text/html').body.textContent.replace(/\s+/g, ' ').trim();
}

export function getSource(url) {
    const line = document.createElement('p');
    const link = document.createElement('a');
    link.href = url;
    link.textContent = new URL(url).host || url;
    line.append('From ', link);
    return line.outerHTML;
}

/** Downloads the images. What is missing in the result is counted in failed. */
export async function loadImages(images) {
    const loaded = await Promise.all(images.slice(0, MOST_IMAGES).map(x => load(x).catch(() => null)));
    const result = { images: [], failed: Math.max(0, images.length - MOST_IMAGES) };
    let bytes = 0;
    for (const image of loaded) {
        if (!image || bytes + (image.blob?.size ?? 0) > MOST_BYTES) {
            result.failed++;
        } else if (!image.isSmall) {
            bytes += image.blob.size;
            result.images.push({ title: image.title, content: await toBase64(image.blob) });
        }
    }
    return result;
}

async function load({ url, title }) {
    const response = await fetch(url, { signal: AbortSignal.timeout(15000) });
    if (!response.ok)
        return null;

    let blob = await response.blob();
    const image = new Image();
    image.src = URL.createObjectURL(blob);
    try {
        await image.decode();
        if (Math.min(image.naturalWidth, image.naturalHeight) < SMALLEST_IMAGE)
            return { isSmall: true };
        // The app can't store other ones, like AVIF and SVG
        if (!TYPES.includes(blob.type)) {
            const canvas = new OffscreenCanvas(image.naturalWidth, image.naturalHeight);
            canvas.getContext('2d').drawImage(image, 0, 0);
            blob = await canvas.convertToBlob({ type: 'image/png' });
        }
    } finally {
        URL.revokeObjectURL(image.src);
    }
    return { title, blob };
}

function toBase64(blob) {
    return new Promise((resolve, reject) => {
        const reader = new FileReader();
        reader.onload = () => resolve(reader.result.slice(reader.result.indexOf(',') + 1));
        reader.onerror = () => reject(reader.error);
        reader.readAsDataURL(blob);
    });
}
