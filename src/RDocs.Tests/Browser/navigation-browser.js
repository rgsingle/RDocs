// Verify the real global script's disclosure and keyboard behavior.
document.addEventListener('DOMContentLoaded', () => {
  const result = document.getElementById('result');
  // Report checks through the DOM for headless execution.
  function check(condition, message) { if (!condition) throw new Error(message); }
  try {
    const parent = document.getElementById('parent');
    const child = document.getElementById('child');
    const group = document.getElementById('group');
    const nested = document.getElementById('nested');
    const invalid = document.getElementById('invalid');
    check(invalid.hidden && !invalid.nextElementSibling.hidden, 'Duplicate target IDs preserve the visible fallback');
    check(!parent.hidden && group.hidden && parent.getAttribute('aria-expanded') === 'false', 'Parent starts collapsed');
    parent.click();
    check(!group.hidden && parent.getAttribute('aria-expanded') === 'true', 'Parent opens');
    check(group.classList.contains('rdoc-nav-flip') && group.getBoundingClientRect().right <= document.documentElement.clientWidth, 'Right-edge menu flips into view');
    child.click();
    check(!nested.hidden && child.getAttribute('aria-expanded') === 'true', 'Child opens');
    document.getElementById('nested-link').focus();
    document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    check(nested.hidden && document.activeElement === child && !group.hidden, 'Escape closes and focuses child');
    document.activeElement.dispatchEvent(new KeyboardEvent('keydown', { key: 'Escape', bubbles: true }));
    check(group.hidden && document.activeElement === parent, 'Escape closes and focuses parent');
    parent.click();
    document.querySelector('main').click();
    check(group.hidden && parent.getAttribute('aria-expanded') === 'false', 'Outside click closes');
    result.dataset.status = 'passed';
  } catch (error) {
    result.dataset.status = 'failed';
    result.textContent = error.message;
  }
});
