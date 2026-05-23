/** @type {import('tailwindcss').Config} */
module.exports = {
  content: [
    "./Views/**/*.cshtml",
    "./wwwroot/js/**/*.js"
  ],
  theme: {
    extend: {
      fontFamily: {
        sans: ['Inter', 'sans-serif'],
        mono: ['JetBrains Mono', 'monospace'],
      },
      colors: {
        bg: {
          base:    '#f8fafc',
          surface: '#f1f5f9',
          card:    '#ffffff',
          border:  '#e2e8f0',
          hover:   '#ede9fe',   // viola-tinted hover (light)
        },
        text: {
          primary:   '#0f172a',
          secondary: '#475569',
          muted:     '#94a3b8',
        },
        accent:        '#7c3aed',   // viola primario
        'accent-light':'#a855f7',   // viola chiaro (hover)
        positive:      '#16a34a',
        negative:      '#dc2626',
      },
    },
  },
  plugins: [],
}
