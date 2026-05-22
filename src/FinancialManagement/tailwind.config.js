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
          base:    '#0a0a0a',
          surface: '#111111',
          card:    '#1a1a1a',
          border:  '#2a2a2a',
          hover:   '#1e1a2e',   // viola-tinted hover
        },
        text: {
          primary:   '#f0f0f0',
          secondary: '#a0a0a0',
          muted:     '#606060',
        },
        accent:        '#7c3aed',   // viola primario
        'accent-light':'#a855f7',   // viola chiaro (hover)
        positive:      '#22c55e',
        negative:      '#ef4444',
      },
    },
  },
  plugins: [],
}
