// Visual inputs only: skill charges, consumable counts, and level calibration.
(() => {
  const width = 340, height = 108, ringRadius = 13;
  const defaults = () => ({charges: 2, throwables: 3, medical: 2, calibration: .65});
  const count = value => Number.isFinite(Number(value)) ? Math.max(0, Math.floor(Number(value))) : 0;
  const fraction = value => Number.isFinite(Number(value)) ? Math.max(0, Math.min(1, Number(value))) : 0;
  function markup(state, icons = {}) {
    const image = (name, x, y) => `<image href="${icons[name] || `../../Docs/UI/Source/ActionHudV01/${name}.png`}" x="${x}" y="${y}" width="64" height="64"/>`;
    const ringLength = 2 * Math.PI * ringRadius;
    return `<defs><filter id="action-hud-shadow" x="-20%" y="-20%" width="140%" height="160%" color-interpolation-filters="sRGB"><feDropShadow dx="0" dy="1" stdDeviation="1.2" flood-color="#000000" flood-opacity=".9"/></filter></defs>
      ${HudPanelDesign.rect('skill-panel', 0, 0, 108, 108)}
      ${HudPanelDesign.rect('throwable-panel', 116, 0, 108, 108)}
      ${HudPanelDesign.rect('medical-panel', 232, 0, 108, 108)}
      <g fill="#FFFFFF" font-family="Segoe UI, sans-serif" font-weight="600" style="font-variant-numeric:tabular-nums" filter="url(#action-hud-shadow)">
        <g transform="translate(116 0)" data-action-slot="skill" data-slot-width="108" data-slot-height="108">
          <path data-skill-icon="" d="M58 10 38 34H50L44 55 70 28H58L64 10Z"/>
          <text data-action-count="charges" x="94" y="56" text-anchor="end" font-size="20">${state.charges}</text>
          <g data-calibration="${state.calibration}" fill="none" stroke-width="2.5">
            <circle cx="54" cy="82" r="${ringRadius}" stroke="#FFFFFF" stroke-opacity=".2"/>
            <circle data-calibration-fill="" cx="54" cy="82" r="${ringRadius}" stroke="#FFFFFF" transform="rotate(-90 54 82)"
              stroke-dasharray="${ringLength}" stroke-dashoffset="${ringLength * (1 - state.calibration)}" visibility="${state.calibration === 0 ? 'hidden' : 'visible'}"/>
          </g>
        </g>
        <g transform="translate(-116 0)" data-action-slot="throwable" data-slot-width="108" data-slot-height="108">
          ${image('grenade-frag', 138, 14)}
          <text data-action-count="throwables" x="210" y="94" text-anchor="end" font-size="20">${state.throwables}</text>
        </g>
        <g data-action-slot="medical" data-slot-width="108" data-slot-height="108">
          ${image('first-aid', 254, 14)}
          <text data-action-count="medical" x="326" y="94" text-anchor="end" font-size="20">${state.medical}</text>
        </g>
      </g>`;
  }
  function assetSvg(state = defaults(), icons = {}) {
    return `<svg xmlns="http://www.w3.org/2000/svg" width="${width}" height="${height}" viewBox="0 0 ${width} ${height}">${markup(state, icons)}</svg>\n`;
  }
  function mount(element, initial = {}) {
    const state = defaults();
    function inspect() { return {...state}; }
    function set(next) {
      for (const key of ['charges', 'throwables', 'medical']) if (Object.hasOwn(next, key)) state[key] = count(next[key]);
      if (Object.hasOwn(next, 'calibration')) state.calibration = fraction(next.calibration);
      element.innerHTML = markup(state);
      if (initial.weaponSideSkill) {
        element.querySelector('[data-action-slot="skill"]').setAttribute('transform', 'translate(-51 140) scale(1.1)');
        element.querySelector('[data-action-slot="throwable"]').setAttribute('transform', 'translate(-88 0)');
        element.querySelector('[data-action-slot="medical"]').setAttribute('transform', 'translate(-28 0)');
      }
      return inspect();
    }
    set(initial);
    return {set, inspect};
  }
  globalThis.ActionHudDesign = {width, height, ringRadius, defaults, markup, assetSvg, mount};
})();
