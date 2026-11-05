const maxEntries = 200;
const maxEntryLength = 2000;
const consoleLevels = ['debug', 'log', 'info', 'warn', 'error'];
const browserPatterns = [
    ['Edge', /Edg\/([\d.]+)/],
    ['Opera', /OPR\/([\d.]+)/],
    ['Firefox', /Firefox\/([\d.]+)/],
    ['Chrome', /Chrome\/([\d.]+)/],
    ['Safari', /Version\/([\d.]+).*Safari/],
];
const platformPatterns = [
    ['Windows', /Windows/],
    ['Android', /Android/],
    ['iOS', /iPhone|iPad|iPod/],
    ['macOS', /Mac OS X/],
    ['ChromeOS', /CrOS/],
    ['Linux', /Linux/],
];

const entries = [];
let capturing = false;

export function startCapture() {
    if (capturing) {
        return;
    }
    capturing = true;
    for (const level of consoleLevels) {
        const original = console[level];
        console[level] = (...args) => {
            record(level, args.map(describe).join(' '));
            original.apply(console, args);
        };
    }
    window.addEventListener('error', event => record('error', describe(event.error ?? event.message)));
    window.addEventListener('unhandledrejection', event => record('error', `Unhandled rejection: ${describe(event.reason)}`));
}

export function record(level, message) {
    const text = message.length > maxEntryLength ? `${message.slice(0, maxEntryLength)}…` : message;
    entries.push(`${new Date().toISOString().slice(11, 23)} ${level.padEnd(5)} ${text}`);
    if (entries.length > maxEntries) {
        entries.shift();
    }
}

export function collect() {
    return {
        browser: browserName(),
        platform: platformName(),
        userAgent: navigator.userAgent,
        displayMode: matchMedia('(display-mode: browser)').matches ? 'browser tab' : 'installed app',
        fileSystemAccess: !!window.showDirectoryPicker,
        language: navigator.language,
        viewport: `${window.innerWidth}x${window.innerHeight}`,
        url: location.href,
        online: navigator.onLine,
        log: entries.join('\n'),
    };
}

export function openUrl(url) {
    const opened = window.open(url, '_blank');
    if (!opened) {
        return false;
    }
    opened.opener = null;
    return true;
}

function describe(value) {
    if (typeof value === 'string') {
        return value;
    }
    if (value instanceof Error) {
        return value.stack || `${value.name}: ${value.message}`;
    }
    if (value === null || value === undefined || typeof value !== 'object') {
        return String(value);
    }
    try {
        return JSON.stringify(value);
    } catch {
        return String(value);
    }
}

function browserName() {
    const brands = navigator.userAgentData?.brands?.filter(brand => !/Not.?A.?Brand/i.test(brand.brand));
    if (brands?.length) {
        const brand = brands.find(candidate => candidate.brand !== 'Chromium') ?? brands[0];
        return `${brand.brand} ${brand.version}`;
    }
    for (const [name, pattern] of browserPatterns) {
        const match = navigator.userAgent.match(pattern);
        if (match) {
            return `${name} ${match[1]}`;
        }
    }
    return 'Unknown browser';
}

function platformName() {
    if (navigator.userAgentData?.platform) {
        return navigator.userAgentData.platform;
    }
    for (const [name, pattern] of platformPatterns) {
        if (pattern.test(navigator.userAgent)) {
            return name;
        }
    }
    return navigator.platform || 'unknown OS';
}
