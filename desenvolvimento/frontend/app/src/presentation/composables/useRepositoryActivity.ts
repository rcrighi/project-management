import { ref } from 'vue'
import type { RepositoryActivity } from '@/domain/sourceControl/RepositoryActivity'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type Deps = Pick<Container, 'getRepositoryActivity'>

export function useRepositoryActivity(deps: Deps, projectId: string) {
  const items = ref<RepositoryActivity[]>([])
  const loading = ref(false)
  const error = ref('')

  async function load() {
    loading.value = true
    error.value = ''
    try {
      const result = await deps.getRepositoryActivity.execute(projectId)
      items.value = Array.isArray(result) ? result : [] // resposta fora do formato não derruba o dashboard
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível consultar os repositórios.')
    } finally {
      loading.value = false
    }
  }

  return { items, loading, error, load }
}
