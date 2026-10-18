import { ref } from 'vue'

const KEY = 'kronyx.sidebar.expanded'

function read(): boolean {
  try {
    return localStorage.getItem(KEY) === 'true'
  } catch {
    return false
  }
}

/** Estado do menu lateral (compacto só com ícones, ou expandido com rótulos), lembrado entre sessões. */
const expanded = ref(read())

export function useSidebar() {
  function toggle() {
    expanded.value = !expanded.value
    try {
      localStorage.setItem(KEY, String(expanded.value))
    } catch {
      // sem persistência (modo privado, etc.); o estado continua valendo na sessão
    }
  }
  return { expanded, toggle }
}
