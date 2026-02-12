// Camera panel - shows one camera at a time with prev/next navigation
// Pages call window.updateCameraPanel(data) from their onmessage handlers
// Each page provides a <div id="cameraPanel"></div> placeholder inside a .grid container
(function() {
    var panel = document.getElementById('cameraPanel');
    if (!panel) return;

    // Build panel HTML inside the placeholder
    panel.className = 'panel camera-viewer';
    panel.style.display = 'none';
    panel.innerHTML =
        '<div class="panel-header"><h3>External Camera</h3></div>' +
        '<div class="camera-viewer-nav">' +
            '<button class="camera-viewer-btn" id="camPrev">&lt; Prev</button>' +
            '<span id="camName">-</span>' +
            '<button class="camera-viewer-btn" id="camNext">Next &gt;</button>' +
        '</div>' +
        '<img id="camImage" class="camera-viewer-img" alt="Camera feed">';

    var prevBtn = document.getElementById('camPrev');
    var nextBtn = document.getElementById('camNext');
    var nameEl = document.getElementById('camName');
    var imgEl = document.getElementById('camImage');

    var cameras = [];
    var currentIndex = 0;
    var refreshTimer = null;

    function setGridColumns(show) {
        var row = panel.parentElement;
        if (!row || !row.classList.contains('grid')) return;
        if (show) row.classList.add('grid-2');
        else row.classList.remove('grid-2');
    }

    function showCamera() {
        if (cameras.length === 0) return;
        var cam = cameras[currentIndex];
        nameEl.textContent = cam.name + ' (' + (currentIndex + 1) + '/' + cameras.length + ')';
        imgEl.src = '/camera/' + cam.index + '.jpg?t=' + Date.now();
        imgEl.alt = cam.name;
    }

    prevBtn.addEventListener('click', function() {
        if (cameras.length === 0) return;
        currentIndex = (currentIndex - 1 + cameras.length) % cameras.length;
        showCamera();
    });

    nextBtn.addEventListener('click', function() {
        if (cameras.length === 0) return;
        currentIndex = (currentIndex + 1) % cameras.length;
        showCamera();
    });

    function camerasChanged(a, b) {
        if (a.length !== b.length) return true;
        for (var i = 0; i < a.length; i++) {
            if (a[i].index !== b[i].index || a[i].name !== b[i].name) return true;
        }
        return false;
    }

    function refreshImage() {
        if (panel.style.display === 'none') return;
        if (cameras.length === 0) return;
        var cam = cameras[currentIndex];
        imgEl.src = '/camera/' + cam.index + '.jpg?t=' + Date.now();
    }

    window.updateCameraPanel = function(data) {
        var newCameras = data.cameras || [];

        if (newCameras.length === 0) {
            panel.style.display = 'none';
            setGridColumns(false);
            cameras = [];
            if (refreshTimer) { clearInterval(refreshTimer); refreshTimer = null; }
            return;
        }

        var changed = camerasChanged(cameras, newCameras);
        if (changed) {
            cameras = newCameras;
            currentIndex = 0;
        }

        panel.style.display = '';
        setGridColumns(true);
        showCamera();

        if (!refreshTimer) {
            refreshTimer = setInterval(refreshImage, 5500);
        }
    };
})();
