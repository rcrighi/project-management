import { computed, ref } from 'vue'

export type ThemePreference = 'system' | 'light' | 'dark'
const KEY = 'kronyx.theme'

function read(): ThemePreference {
  try {
    const v = localStorage.getItem(KEY)
    if (v === 'light' || v === 'dark' || v === 'system') return v
  } catch {
    // sem armazenamento: acompanha o sistema
  }
  return 'system'
}

function systemPrefersDark(): boolean {
  return typeof window !== 'undefined' && typeof window.matchMedia === 'function' && window.matchMedia('(prefers-color-scheme: dark)').matches
}

/** Preferência escolhida pela pessoa; "system" acompanha o sistema operacional. */
const preference = ref<ThemePreference>(read())
const systemDark = ref(systemPrefersDark())
const resolved = computed<'light' | 'dark'>(() => (preference.value === 'system' ? (systemDark.value ? 'dark' : 'light') : preference.value))

function apply() {
  if (typeof document === 'undefined') return
  document.documentElement.dataset.theme = resolved.value
}

if (typeof window !== 'undefined' && typeof window.matchMedia === 'function') {
  const mq = window.matchMedia('(prefers-color-scheme: dark)')
  const onChange = (e: MediaQueryListEvent) => { systemDark.value = e.matches; apply() }
  if (mq.addEventListener) mq.addEventListener('change', onChange)
}

export function initTheme() { apply() }

export function useTheme() {
  function setTheme(next: ThemePreference) {
    preference.value = next
    try {
      localStorage.setItem(KEY, next)
    } catch {
      // preferência vale só na sessão
    }
    apply()
  }
  return { preference, resolved, setTheme }
}
