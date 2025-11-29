// API call wrappers used by app.js
async function getMonitorCount() {
    try {
        const res = await fetch('/monitor-count');
        if (!res.ok) return null;
        const v = await res.json();
        return (typeof v === 'number') ? v : null;
    } catch (e) {
        console.warn('getMonitorCount failed', e);
        return null;
    }
}

async function getWindows(includeIcon = true) {
    try {
        const url = '/windows' + (includeIcon ? '?includeIcon=true' : '');
        const res = await fetch(url);
        if (!res.ok) return [];
        return await res.json();
    } catch (e) {
        console.warn('getWindows failed', e);
        return [];
    }
}


async function focus(handle) {
    try {
        const res = await fetch('/focus/' + handle, { method: 'POST' });
        return res.ok;
    } catch (e) {
        console.error('postFocus failed', e);
        return false;
    }
}

async function moveToMonitor(handle, monitorIndex) {
    try {
        const res = await fetch('/move-to-monitor/' + handle + '/' + monitorIndex, { method: 'POST' });
        return res.ok;
    } catch (e) {
        console.error('postMoveToMonitor failed', e);
        return false;
    }
}

