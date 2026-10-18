import { onMounted, ref } from 'vue'
import { defaultPublicSettings, type PublicSettings } from '@/domain/settings/Settings'
import type { Container } from '@/infrastructure/di/container'
import { useAppIdentity } from './useAppIdentity'

/** Carrega as configurações públicas da tela de login; se a API falhar, usa os padrões. */
export function usePublicSettings(deps: Pick<Container, 'getPublicSettings'>) {
  const settings = ref<PublicSettings>(defaultPublicSettings())
  const loading = ref(true)
  const { setAppName } = useAppIdentity()

  async function load() {
    loading.value = true
    try {
      settings.value = await deps.getPublicSettings.execute()
      setAppName(settings.value.appName)
    } catch {
      settings.value = defaultPublicSettings()
    } finally {
      loading.value = false
    }
  }

  onMounted(load)
  return { settings, loading, load }
}
