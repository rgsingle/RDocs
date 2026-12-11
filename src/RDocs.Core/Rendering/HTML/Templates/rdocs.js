// RDocs global behavior: enable procedure buttons only when their next target is valid.
(() => {
  // Resolve only the immediate next step within the current procedure.
  function targetFor(button) {
    const current = button.closest('[data-rdoc-step]');
    const procedure = button.closest('[data-rdoc-procedure]');
    if (!current || !procedure || current.closest('[data-rdoc-procedure]') !== procedure) return null;
    const steps = Array.from(procedure.querySelectorAll('[data-rdoc-step]'))
      .filter(step => step.closest('[data-rdoc-procedure]') === procedure);
    const index = steps.indexOf(current);
    const next = index >= 0 ? steps[index + 1] : null;
    const id = button.getAttribute('data-rdoc-next');
    if (!next || !id || next.id !== id) return null;
    const matches = Array.from(document.querySelectorAll('[id]')).filter(element => element.id === id);
    return matches.length === 1 && matches[0] === next ? next : null;
  }

  // Reveal controls only after their targets have been validated.
  function initialize() {
    document.querySelectorAll('button[data-rdoc-next]').forEach(button => {
      if (!targetFor(button)) return;
      button.hidden = false;
      if (button.dataset.rdocInitialized) return;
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

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize);
  else initialize();
})();
