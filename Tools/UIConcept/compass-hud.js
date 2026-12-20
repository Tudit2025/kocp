// Prototype compass: a 120-degree circular cap enclosing the bottom HUD.
(() => {
  function mount(element, initialHeading = 0) {
    let heading = 0;
    function set(value) {
      heading = Number.isFinite(Number(value)) ? ((Number(value) % 360) + 360) % 360 : 0;
      const point = (angle, radius) => {
        const rad = angle * Math.PI / 180;
        return [960 + radius * Math.sin(rad), 1400 - radius * Math.cos(rad)];
      };
      const start = point(-60, 650), end = point(60, 650);
      const cap = `M${start} A650 650 0 0 1 ${end} Z`;
      const names = {0: 'N', 90: 'E', 180: 'S', 270: 'W'};
      const ticks = [];
      for (let bearing = Math.ceil((heading - 60) / 5) * 5; bearing <= heading + 60; bearing += 5) {
        const relative = bearing - heading, major = bearing % 15 === 0;
        const a = point(relative, 650), b = point(relative, major ? 638 : 644);
        const label = point(relative, 666), normalized = ((bearing % 360) + 360) % 360;
        ticks.push(`<path d="M${a}L${b}" stroke="white" stroke-opacity="${major ? .8 : .4}"/>`);
        if (major) ticks.push(`<text x="${label[0]}" y="${label[1]}" text-anchor="middle" font-size="12">${names[normalized] || normalized}</text>`);
      }
      element.innerHTML = `<path d="${cap}" fill="#484848" fill-opacity=".3"/>
        <g fill="white" font-family="Segoe UI, sans-serif" style="filter:drop-shadow(0 1px 1px #000)">
          <path d="M${start} A650 650 0 0 1 ${end}" fill="none" stroke="white" stroke-opacity=".4"/>
          ${ticks.join('')}<path d="M955 735H965L960 742Z"/>
          <g font-size="12" text-anchor="middle" opacity=".85">
            <text x="872" y="785">G</text><text x="798" y="925">E</text><text x="1048" y="785">H</text>
            <text x="1023" y="1070">1 / 2 / 3</text>
          </g>
        </g>`;
      return {heading};
    }
    window.compassPreview = {set, inspect: () => ({heading})};
    return set(initialHeading);
  }
  globalThis.CompassHudDesign = {mount};
})();
