// Leaflet map with clustered markers, used by PointsMap.razor. Leaflet is loaded with the first map.
let leaflet;

function loadScript(src) {
  return new Promise((resolve, reject) => {
    const script = document.createElement('script');
    script.src = src;
    script.onload = resolve;
    script.onerror = () => reject(new Error(`${src} not loaded`));
    document.head.append(script);
  });
}

/** @param texts { zoomIn, zoomOut, hours, codYes, codNo, choose } in the current language */
export async function create(element, dotnet, texts) {
  // markercluster extends the global L, so it goes second; a failed load is tried again with the next map
  leaflet ??= loadScript('lib/leaflet.js').then(() => loadScript('lib/leaflet.markercluster.js'));
  try {
    await leaflet;
  } catch (e) {
    leaflet = undefined;
    throw e;
  }

  const map = L.map(element, { zoomControl: false });
  let zoom;
  const translate = (t) => {
    texts = t;
    zoom?.remove();
    zoom = L.control.zoom({ zoomInTitle: t.zoomIn, zoomOutTitle: t.zoomOut }).addTo(map);
    map.closePopup(); // the next one is translated
  };
  translate(texts);
  L.tileLayer('https://tile.openstreetmap.org/{z}/{x}/{y}.png', {
    maxZoom: 19,
    attribution: '&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a>',
  }).addTo(map);
  const cluster = L.markerClusterGroup({ showCoverageOnHover: false });
  map.addLayer(cluster);
  const markers = new Map();

  // Only the user's moves are reported (drag, wheel, zoom buttons, keys), not those made by code,
  // so clicking a row does not shrink the list. A move that starts right after user input is the user's.
  let lastUserInput = Number.NEGATIVE_INFINITY;
  for (const type of ['pointerdown', 'wheel', 'keydown', 'touchstart']) {
    element.addEventListener(type, (e) => {
      // a click / Enter on a point opens its popup – the auto-pan that follows is not the user's move
      // (cluster bubbles are markers too, but clicking one is the user zooming in)
      const onPoint = e.target.closest('.leaflet-popup') || (e.target.closest('.leaflet-marker-icon') && !e.target.closest('.marker-cluster'));
      lastUserInput = onPoint ? Number.NEGATIVE_INFINITY : performance.now();
    }, { passive: true });
  }
  let userMove = false;
  map.on('movestart', () => (userMove = performance.now() - lastUserInput < 600));
  map.on('moveend', () => {
    if (!userMove) return;
    userMove = false;
    const b = map.getBounds();
    dotnet.invokeMethodAsync('OnViewChanged', b.getSouth(), b.getWest(), b.getNorth(), b.getEast());
  });

  /** Popup built from DOM nodes (textContent), never from HTML strings – point texts come from an API. */
  const popup = (p) => {
    const el = (tag, cls, text) => {
      const node = document.createElement(tag);
      if (cls) node.className = cls;
      if (text != null) node.textContent = text;
      return node;
    };
    const box = el('div', 'small');
    const title = el('div', 'fw-semibold');
    title.append(el('code', '', p.pointCode));
    box.append(title, el('div', '', `${p.streetName ?? ''} ${p.buildingNumber ?? ''}`.trim()));
    box.append(el('div', 'text-muted', `${p.zipCode ?? ''} ${p.city}`.trim()));
    if (p.location) box.append(el('div', 'fst-italic', p.location));
    if (p.openingHours) box.append(el('div', '', texts.hours.replace('{hours}', () => p.openingHours)));
    box.append(el('div', '', p.cashOnDelivery ? texts.codYes : texts.codNo));
    const select = el('button', 'btn btn-sm btn-primary mt-2', texts.choose);
    select.type = 'button';
    select.addEventListener('click', () => dotnet.invokeMethodAsync('OnSelected', p.pointCode));
    box.append(select);
    return box;
  };

  return {
    translate,
    draw(points) {
      cluster.clearLayers();
      markers.clear();
      const bounds = [];
      for (const p of points) {
        if (p.latitude == null || p.longitude == null) continue; // no coordinates: list only
        const icon = L.divIcon({ className: 'point-marker point-ppp', iconSize: [18, 18], iconAnchor: [9, 9], popupAnchor: [0, -9] });
        const marker = L.marker([p.latitude, p.longitude], { icon, title: `${p.pointCode} ${p.streetName ?? ''}`, keyboard: true });
        marker.bindPopup(() => popup(p));
        marker.on('popupopen', () => dotnet.invokeMethodAsync('OnFocused', p.pointCode));
        cluster.addLayer(marker);
        markers.set(p.pointCode, marker);
        bounds.push([p.latitude, p.longitude]);
      }
      if (bounds.length) map.fitBounds(bounds, { padding: [24, 24], maxZoom: 15 });
      else map.setView([52.07, 19.48], 6); // Poland
    },
    /** List → map: zoom to the point (opening its cluster) and open its popup. */
    focus(code) {
      const marker = markers.get(code);
      if (!marker) return;
      lastUserInput = Number.NEGATIVE_INFINITY; // the zoom below is ours, not the user's
      element.scrollIntoView({ behavior: 'smooth', block: 'center' });
      cluster.zoomToShowLayer(marker, () => {
        map.setView(marker.getLatLng(), Math.max(map.getZoom(), 16));
        marker.openPopup();
      });
    },
    dispose() {
      map.remove();
    },
  };
}
