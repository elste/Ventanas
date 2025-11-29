let windows = [];
let monitorCount = 1;
let rowTemplate = null;
let grid = null;

function windowToRow(window) {
    const row = document.createElement('div');

    row.innerHTML = rowTemplate;

    const cell1 = row.querySelector('.cell-1')
    cell1.innerHTML = ''; //todo: order handle icon

    // cell-4: icona del processo
    const cell4 = row.querySelector('.cell-4');
    if (cell4) {
        let img = cell4.querySelector('.process-icon');
        img.src = `data:image/png;base64,${window.iconPngBase64}`;
    }

    const processName = row.querySelector('.process-name')
    processName.innerText = window.processName;

    const title = row.querySelector('.title')
    title.innerText = window.title;

    const cell3 = row.querySelector('.cell-3')
    const monitorButton = row.querySelector('.monitor-button')

    // resolve a stable handle value from the window object (try common property names)
    const handleValue = window.handle ?? window.Handle ?? window.key ?? window.Key ?? window.hWnd ?? window.HandleValue ?? null;

    for (let i = 1; i <= monitorCount; i++) {
        const button = monitorButton.cloneNode(true);
        button.innerText = `M${i}`;
        button.title = `Monitor ${i}`;
        button.setAttribute('aria-label', `Monitor ${i}`);

        // attach dataset and click handler to move the window
        button.dataset.handle = String(handleValue ?? '');
        button.dataset.monitorIndex = String(i - 1); // backend expects zero-based index

        button.addEventListener('click', async (ev) => {
            ev.preventDefault();
            const h = ev.currentTarget.dataset.handle;
            const mi = parseInt(ev.currentTarget.dataset.monitorIndex, 10);
            if (!h) {
                console.warn('moveToMonitor: no handle for this window');
                return;
            }
            try {
                const ok = await moveToMonitor(h, mi);
                if (!ok) console.error('moveToMonitor returned false');
            } catch (e) {
                console.error('moveToMonitor failed', e);
            }
        });

        cell3.appendChild(button)
    }

    cell3.removeChild(monitorButton);
    row.classList.add('grid-row');

    return row;
}

async function load() {
    try {
        rowTemplate = document.getElementById('row-template').innerHTML;
        monitorCount = await getMonitorCount();
        windows = await getWindows(true);
        grid = document.getElementById('grid');


        for (const window of windows) {
            const row = windowToRow(window);
            grid.appendChild(row);
        }


    } catch (e) {
        console.error('load failed', e);
    }
}


load();
