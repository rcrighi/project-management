import { ref } from 'vue'
import { DEFAULT_APP_NAME } from '@/domain/settings/Settings'

/** Identidade da aplicação, compartilhada entre as telas (nome exibido no cabeçalho e no login). */
const appName = ref(DEFAULT_APP_NAME)
let loaded = false

export function useAppIdentity() {
  function setAppName(name: string) {
    appName.value = name.trim() || DEFAULT_APP_NAME
    loaded = true
  }
  return { appName, setAppName, isLoaded: () => loaded }
}
