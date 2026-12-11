// RDocs global behavior: enable procedure buttons only when their next target is valid.
(() => {
  const procedureSelector = '[data-rdocs-procedure], [data-rdoc-procedure]';
  const stepSelector = '[data-rdocs-step], [data-rdoc-step]';

  // Resolve only the immediate next step within the current procedure.
  function targetFor(button) {
    const current = button.closest(stepSelector);
    const procedure = button.closest(procedureSelector);
    if (!current || !procedure || current.closest(procedureSelector) !== procedure) return null;
    const steps = Array.from(procedure.querySelectorAll(stepSelector))
      .filter(step => step.closest(procedureSelector) === procedure);
    const index = steps.indexOf(current);
    const next = index >= 0 ? steps[index + 1] : null;
    const modern = button.getAttribute('data-rdocs-next');
    const legacy = button.getAttribute('data-rdoc-next');
    if (modern !== null && legacy !== null && modern !== legacy) return null;
    const id = modern || legacy;
    if (!next || !id || next.id !== id) return null;
    const matches = Array.from(document.querySelectorAll('[id]')).filter(element => element.id === id);
    return matches.length === 1 && matches[0] === next ? next : null;
  }

  // Reveal controls only after their targets have been validated.
  function initialize() {
    document.querySelectorAll('button[data-rdocs-next], button[data-rdoc-next]').forEach(button => {
      if (!targetFor(button)) return;
      button.hidden = false;
      if (button.dataset.rdocsInitialized || button.dataset.rdocInitialized) return;
      button.dataset.rdocsInitialized = 'true';
      button.dataset.rdocInitialized = 'true';
      button.addEventListener('click', () => {
        const target = targetFor(button);
        if (!target) {
          button.hidden = true;
          return;
        }
        target.focus({ preventScroll: true });
        const reduced = window.matchMedia && window.matchMedia('(prefers-reduced-motion: reduce)').matches;
        target.scrollIntoView({ behavior: reduced ? 'instant' : 'smooth', block: 'start' });
      });
    });
  }

  // Enhance complete menu disclosures only; untouched lists remain usable without scripting.
  function initializeNavigation() {
    document.querySelectorAll('.rdoc-site-nav').forEach(nav => {
      if (nav.dataset.rdocsNavigationInitialized) return;
      const buttons = Array.from(nav.querySelectorAll('button.rdoc-nav-toggle'));
      const pairs = buttons.map(button => {
        const id = button.getAttribute('aria-controls');
        const matches = Array.from(document.querySelectorAll('[id]')).filter(element => element.id === id);
        const list = matches.length === 1 ? matches[0] : null;
        return list && list.tagName === 'UL' && list.parentElement === button.parentElement ? [button, list] : null;
      });
      if (pairs.some(pair => !pair)) return;
      nav.dataset.rdocsNavigationInitialized = 'true';
      const close = (button, list) => {
        list.hidden = true;
        button.setAttribute('aria-expanded', 'false');
        pairs.forEach(([childButton, childList]) => {
          if (list.contains(childButton)) {
            childList.hidden = true;
            childButton.setAttribute('aria-expanded', 'false');
          }
        });
      };
      pairs.forEach(([button, list]) => {
        close(button, list);
        button.hidden = false;
        button.addEventListener('click', () => {
          if (!list.hidden) { close(button, list); return; }
          pairs.forEach(([other, otherList]) => {
            if (other !== button && other.parentElement.parentElement === button.parentElement.parentElement)
              close(other, otherList);
          });
          list.hidden = false;
          button.setAttribute('aria-expanded', 'true');
          list.classList.remove('rdoc-nav-flip');
          if (list.getBoundingClientRect().right > document.documentElement.clientWidth)
            list.classList.add('rdoc-nav-flip');
        });
      });
      nav.addEventListener('keydown', event => {
        if (event.key !== 'Escape') return;
        const open = pairs.filter(([button, list]) => !list.hidden && button.parentElement.contains(event.target));
        if (!open.length) return;
        const [button, list] = open[open.length - 1];
        close(button, list);
        button.focus();
        event.preventDefault();
      });
      document.addEventListener('click', event => {
        if (!nav.contains(event.target)) pairs.forEach(([button, list]) => close(button, list));
      });
      nav.classList.add('rdoc-nav-enhanced');
    });
  }

  // Initialize the independent enhancements after the document is ready.
  function initializeAll() { initialize(); initializeNavigation(); }
  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initializeAll);
  else initializeAll();
})();
