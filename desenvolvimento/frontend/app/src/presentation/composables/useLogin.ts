import { ref } from 'vue'
import { translate } from '../i18n'
import type { Container } from '@/infrastructure/di/container'

type LoginDeps = Pick<Container, 'login' | 'endpointSettings'>

export function useLogin(deps: LoginDeps) {
  const loading = ref(false)
  const error = ref<string | null>(null)
  const info = ref<string | null>(null)

  async function submit(login: string, password: string): Promise<boolean> {
    loading.value = true
    error.value = null
    info.value = null
    try {
      await deps.login.execute(login, password)
      return true
    } catch (e) {
      error.value = e instanceof Error ? e.message : translate('login.unexpected')
      return false
    } finally {
      loading.value = false
    }
  }

  function restoreEndpoint() {
    deps.endpointSettings.restoreDefault()
    error.value = null
    info.value = translate('login.endpointRestored')
  }

  return { loading, error, info, submit, restoreEndpoint }
}
