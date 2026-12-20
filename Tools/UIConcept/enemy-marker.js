// Shared vector geometry with enemy and ally palettes for overhead markers.
(() => {
  const width = 20, height = 8;
  const triangle = `M0 0H${width}L${width / 2} ${height}Z`;
  // A 1-unit outline with a .5-unit transparent gap, offset equally from
  // all three edges. Rounded joins keep the wide triangle's corners compact.
  const strokeWidth = 1, offset = 1;
  const slope = height / (width / 2);
  const sideOffset = offset * Math.hypot(1, slope);
  const left = (-offset - sideOffset) / slope;
  const outline = `M${left} ${-offset}H${width - left}L${width / 2} ${height + sideOffset}Z`;
  const defenseBounds = {x: left - strokeWidth / 2, y: -offset - strokeWidth / 2,
    width: width - 2 * left + strokeWidth, height: height + sideOffset + offset + strokeWidth};
  const assetBounds = {x: -4, y: -2, width: 28, height: 12};
  const clamp = value => Number.isFinite(Number(value)) ? Math.max(0, Math.min(1, Number(value))) : 0;
  function fillPath(health) {
    const value = clamp(health);
    if (value === 0) return '';
    if (value === 1) return triangle;
    const x = width * value;
    // Intersect the triangle with a left-anchored horizontal fill. Width,
    // rather than triangular area, represents the remaining health fraction.
    const y = height * 2 * Math.min(value, 1 - value);
    return `M0 0H${x}V${y}${value > .5 ? `L${width / 2} ${height}` : ''}Z`;
  }
  function createDesign(team, base, fill) {
    const colors = {base, fill, shield: '#5CABF5', plating: '#F5D34F'};
    function paths(health, shield = 0, hasPlating = false) {
      const b = defenseBounds;
      // Clip just the perimeter from left to right. There is no background
      // track. Plating changes this same shield fill's color, never its length.
      const defense = `<svg data-${team}-defense="" x="${b.x}" y="${b.y}" width="${b.width * clamp(shield)}" height="${b.height}" overflow="hidden"><path d="${outline}" transform="translate(${-b.x} ${-b.y})" fill="none" stroke="${hasPlating ? colors.plating : colors.shield}" stroke-width="${strokeWidth}" stroke-linejoin="round"/></svg>`;
      return `<path data-${team}-base="" d="${triangle}" fill="${colors.base}"/><path data-${team}-fill="" d="${fillPath(health)}" fill="${colors.fill}"/>${defense}`;
    }
    function assetSvg(health, shield = 0, hasPlating = false) {
      const b = assetBounds;
      return `<svg xmlns="http://www.w3.org/2000/svg" width="${b.width}" height="${b.height}" viewBox="${b.x} ${b.y} ${b.width} ${b.height}">${paths(health, shield, hasPlating)}</svg>\n`;
    }
    function mount(element, initial = {}) {
      let health = 1, shield = 0, hasPlating = false, observed = true;
      function inspect() { return {health, shield, hasPlating, observed, fillWidth: width * health, shieldFillWidth: defenseBounds.width * shield}; }
      function set(next) {
        if (Object.hasOwn(next, 'health')) health = clamp(next.health);
        if (Object.hasOwn(next, 'shield')) shield = clamp(next.shield);
        if (Object.hasOwn(next, 'hasPlating')) hasPlating = Boolean(next.hasPlating);
        if (Object.hasOwn(next, 'observed')) observed = Boolean(next.observed);
        element.innerHTML = paths(health, shield, hasPlating);
        element.setAttribute('display', observed ? 'inline' : 'none');
        return inspect();
      }
      set(initial);
      return {set, inspect};
    }
    return {width, height, defenseBounds, assetBounds, colors, fillPath, paths, assetSvg, mount};
  }
  globalThis.EnemyMarkerDesign = createDesign('enemy', '#661F25', '#FF3B3B');
  globalThis.AllyMarkerDesign = createDesign('ally', '#1F4D32', '#55D584');
})();
