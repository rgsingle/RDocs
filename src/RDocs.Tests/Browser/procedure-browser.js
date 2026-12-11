// Exercise the real deferred global script against modern, legacy, and mixed markup.
document.addEventListener('DOMContentLoaded', () => {
  const result = document.getElementById('result');
  // Report assertions through the DOM for headless browsers.
  function check(condition, message) {
    if (!condition) throw new Error(message);
  }
  try {
    const modern = document.getElementById('modern-next');
    const legacy = document.getElementById('legacy-next');
    const mixed = document.getElementById('mixed-next');
    check(!modern.hidden && !legacy.hidden && !mixed.hidden, 'Valid controls must be enabled');
    check(document.getElementById('conflicting-next').hidden, 'Conflicting targets must remain hidden');
    check(document.getElementById('skipped-next').hidden, 'A control cannot skip a step');
    check(document.getElementById('cross-procedure-next').hidden, 'A control cannot target another procedure');
    check(document.getElementById('duplicate-next').hidden, 'A duplicate ID must remain hidden');
    const before = location.href;
    const historyLength = history.length;
    let behavior;
    Object.defineProperty(window, 'matchMedia', { configurable: true, value: () => ({ matches: true }) });
    Element.prototype.scrollIntoView = function (options) { behavior = options.behavior; };
    modern.click();
    check(document.activeElement.id === 'modern-second', 'Modern navigation must focus its next step');
    check(behavior === 'instant', 'Reduced motion must use instant scrolling');
    legacy.click();
    check(document.activeElement.id === 'legacy-second', 'Legacy navigation must still work');
    mixed.click();
    check(document.activeElement.id === 'mixed-second', 'Mixed hooks must work');
    check(location.href === before && history.length === historyLength, 'Navigation must not change history');
    document.getElementById('modern-second').id = 'changed';
    modern.click();
    check(modern.hidden, 'An invalidated target must disable its control');
    result.dataset.status = 'passed';
    result.textContent = 'All browser checks passed';
  } catch (error) {
    result.dataset.status = 'failed';
    result.textContent = error.message;
  }
});
