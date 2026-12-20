// Shared gray backplate. Only the background fades; foreground art stays crisp.
(() => {
  const color = '#484848', opacity = .3, feather = 4;
  function rect(id, x, y, width, height) {
    // A narrow, steep fade with a fully transparent outermost unit.
    const ramp = [[0, 0], [1, 0], [2, .25], [3, .75], [feather, 1]];
    const stops = size => [...ramp, ...ramp.slice().reverse().map(([distance, alpha]) => [size - distance, alpha])]
      .map(([distance, alpha]) => `<stop offset="${distance / size}" stop-color="white" stop-opacity="${alpha}"/>`).join('');
    return `<g transform="translate(${x} ${y})" data-hud-panel="${id}">
      <defs>
        <linearGradient id="${id}-horizontal">${stops(width)}</linearGradient>
        <linearGradient id="${id}-vertical" x1="0" y1="0" x2="0" y2="1">${stops(height)}</linearGradient>
        <mask id="${id}-mask-x" maskUnits="userSpaceOnUse" x="0" y="0" width="${width}" height="${height}"><rect width="${width}" height="${height}" fill="url(#${id}-horizontal)"/></mask>
        <mask id="${id}-mask-y" maskUnits="userSpaceOnUse" x="0" y="0" width="${width}" height="${height}"><rect width="${width}" height="${height}" fill="url(#${id}-vertical)"/></mask>
      </defs>
      <g mask="url(#${id}-mask-x)"><rect width="${width}" height="${height}" fill="${color}" fill-opacity="${opacity}" mask="url(#${id}-mask-y)"/></g>
    </g>`;
  }
  globalThis.HudPanelDesign = {color, opacity, feather, rect};
})();
