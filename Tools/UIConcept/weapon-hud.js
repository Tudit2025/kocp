// Visual-only three-slot HUD; weapon state is supplied by the preview.
(() => {
  const width = 316, height = 170;
  const activeWidth = 204, inactiveWidth = 102, inactiveHeight = 42.5;
  const colors = {normal: '#EEF3EF', muted: '#AAB9AF', empty: '#FF5555'};
  const catalog = [
    {id: 'gali', name: 'GALIL ARM', capacity: 50, rounds: 24, reserve: 150},
    {id: 'bm4', name: 'BENELLI M4', capacity: 7, rounds: 0, reserve: 28},
    {id: 'm9a3', name: 'M9A3', capacity: 17, rounds: 17, reserve: 51}
  ];
  const integer = value => Number.isFinite(Number(value)) ? Math.max(0, Math.floor(Number(value))) : 0;
  const defaults = () => ({active: 0, weapons: catalog.map(weapon => ({...weapon}))});
  function markup(state, icons = {}) {
    const icon = (weapon, x, y, w, h) => `<image data-weapon-icon="${weapon.id}" href="${icons[weapon.id] || `../../Assets/Resources/CombatHud/Weapons/${weapon.id}.png`}" x="${x}" y="${y}" width="${w}" height="${h}" preserveAspectRatio="xMidYMid meet"${weapon.rounds === 0 ? ' filter="url(#weapon-empty-tint)"' : ''}/>`;
    const selected = state.weapons[state.active];
    const activeColor = selected.rounds === 0 ? colors.empty : colors.normal;
    const inactive = state.weapons.map((weapon, index) => ({weapon, index})).filter(item => item.index !== state.active);
    return `<defs>
      <filter id="weapon-empty-tint" x="0" y="0" width="100%" height="100%" color-interpolation-filters="sRGB"><feFlood flood-color="${colors.empty}"/><feComposite in2="SourceAlpha" operator="in"/></filter>
      <filter id="weapon-ammo-shadow" x="-20%" y="-40%" width="140%" height="200%" color-interpolation-filters="sRGB"><feDropShadow dx="0" dy="1" stdDeviation="1.2" flood-color="#000000" flood-opacity=".9"/></filter>
      </defs>
      ${HudPanelDesign.rect('weapon-panel', 0, 0, width, height)}
      <g font-family="Segoe UI, Microsoft YaHei, sans-serif" style="font-variant-numeric:tabular-nums">
        <g data-weapon-slot="${state.active}" data-active="true" data-empty="${selected.rounds === 0}" fill="${activeColor}">
          ${icon(selected, 0, 0, activeWidth, height)}
          <g filter="url(#weapon-ammo-shadow)">
            <text x="8" y="145" font-size="26" font-weight="600" data-magazine-rounds="">${selected.rounds}</text>
            <text x="52" y="145" font-size="14" data-magazine-capacity="">/ ${selected.capacity}</text>
            <text x="196" y="145" text-anchor="end" font-size="18" data-reserve="" fill="${colors.normal}">${selected.reserve}</text>
          </g>
        </g>
        ${inactive.map(({weapon, index}, row) => {
          const y = 40 + row * (inactiveHeight + 4), empty = weapon.rounds === 0, color = empty ? colors.empty : colors.muted;
          return `<g data-weapon-slot="${index}" data-active="false" data-empty="${empty}" fill="${color}">
            <g opacity="${empty ? 1 : .75}">${icon(weapon, activeWidth + 10, y, inactiveWidth, inactiveHeight)}</g>
          </g>`;
        }).join('')}
      </g>`;
  }
  function assetSvg(state = defaults(), icons = {}) {
    return `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">${markup(state, icons)}</svg>\n`;
  }
  function mount(element, initial = {}) {
    const state = defaults();
    function inspect() { return {active: state.active, weapons: state.weapons.map(weapon => ({...weapon}))}; }
    function set(next) {
      if (Object.hasOwn(next, 'active')) state.active = Math.min(2, integer(next.active));
      if (Array.isArray(next.weapons)) next.weapons.slice(0, 3).forEach((update, index) => {
        if (!update) return;
        const weapon = state.weapons[index];
        for (const key of ['capacity', 'rounds', 'reserve']) if (Object.hasOwn(update, key)) weapon[key] = integer(update[key]);
        weapon.rounds = Math.min(weapon.capacity, weapon.rounds);
      });
      element.innerHTML = markup(state);
      return inspect();
    }
    set(initial);
    return {set, inspect};
  }
  globalThis.WeaponHudDesign = {width, height, colors, catalog, defaults, markup, assetSvg, mount};
})();
