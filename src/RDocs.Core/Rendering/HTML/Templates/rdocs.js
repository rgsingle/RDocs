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

  if (document.readyState === 'loading') document.addEventListener('DOMContentLoaded', initialize);
  else initialize();
})();
