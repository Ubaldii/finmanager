function showToast(message, type = 'info', duration = 4000) {
  const container = document.getElementById('toast-container');
  const toast = document.createElement('div');

  const colors = {
    success: 'bg-bg-card border-positive/40 text-positive',
    error:   'bg-bg-card border-negative/40 text-negative',
    info:    'bg-bg-card border-bg-border text-text-primary',
  };

  toast.className = `pointer-events-auto border rounded-lg px-4 py-3 text-sm shadow-xl max-w-xs transition-all duration-300 ${colors[type] || colors.info}`;
  toast.textContent = message;
  toast.style.opacity = '0';
  toast.style.transform = 'translateX(1rem)';

  container.appendChild(toast);

  requestAnimationFrame(() => {
    requestAnimationFrame(() => {
      toast.style.opacity = '1';
      toast.style.transform = 'translateX(0)';
    });
  });

  setTimeout(() => {
    toast.style.opacity = '0';
    toast.style.transform = 'translateX(1rem)';
    setTimeout(() => toast.remove(), 300);
  }, duration);
}
