// Shared vector geometry for the browser concept and its flat asset exports.
// Fractions are independent design inputs, not a second gameplay health model.
(() => {
  const layers = {
    health: {radius: 46, width: 6},
    shield: {radius: 54, width: 2},
    plating: {radius: 60, width: 2}
  };
  const colors = {green: '#55D584', yellow: '#F5D34F', red: '#EF554E', shield: '#5CABF5', plating: '#E7B94F'};
  const clamp = value => Number.isFinite(Number(value)) ? Math.max(0, Math.min(1, Number(value))) : 0;
  function mix(a, b, amount) {
    const rgb = hex => [1, 3, 5].map(start => parseInt(hex.slice(start, start + 2), 16));
    const left = rgb(a), right = rgb(b);
    return '#' + left.map((value, i) => Math.round(value + (right[i] - value) * amount).toString(16).padStart(2, '0')).join('').toUpperCase();
  }
  function healthColor(fraction) {
    const value = clamp(fraction);
    if (value >= .5) return mix(colors.yellow, colors.green, (value - .5) / .5);
    // The critical band is red, even before health reaches zero.
    return mix(colors.red, colors.yellow, Math.max(0, (value - .2) / .3));
  }
  function arc(radius, fraction) {
    const value = clamp(fraction);
    if (value === 0) return '';
    if (value === 1) return `M0 ${radius} A${radius} ${radius} 0 1 1 0 ${-radius} A${radius} ${radius} 0 1 1 0 ${radius}`;
    const gap = (1 - value) * Math.PI * 2;
    // Screen-down is the fixed clock origin. In SVG's y-down coordinates,
    // increasing angles remove the ring clockwise from that origin.
    const start = Math.PI / 2 + gap;
    const point = angle => `${(Math.cos(angle) * radius).toFixed(5)} ${(Math.sin(angle) * radius).toFixed(5)}`;
    return `M${point(start)} A${radius} ${radius} 0 ${value > .5 ? 1 : 0} 1 0 ${radius}`;
  }
  function paths(state) {
    return Object.entries(layers).map(([name, layer]) => {
      const color = name === 'health' ? healthColor(state[name]) : colors[name];
      return `<path data-ring="${name}" d="${arc(layer.radius, state[name])}" fill="none" stroke="${color}" stroke-width="${layer.width}" stroke-linecap="butt"/>`;
    }).join('');
  }
  function assetSvg(state) {
    return `<svg xmlns="http://www.w3.org/2000/svg" width="128" height="128" viewBox="-64 -64 128 128">${paths(state)}</svg>\n`;
  }
  function mount(element, initial) {
    let state = {health: 1, shield: 1, plating: 1};
    function set(next) {
      for (const name of Object.keys(layers)) if (Object.hasOwn(next, name)) state[name] = clamp(next[name]);
      element.innerHTML = paths(state);
      return inspect();
    }
    function inspect() { return {...state, healthColor: healthColor(state.health), gapDegrees: (1 - state.health) * 360}; }
    set(initial);
    return {set, inspect};
  }
  globalThis.HealthRingDesign = {layers, colors, clamp, healthColor, arc, paths, assetSvg, mount};
})();
