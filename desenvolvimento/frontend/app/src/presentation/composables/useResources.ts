import { ref } from 'vue'
import type { Resource, ResourceInput } from '@/domain/resources/Resource'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type ResourceDeps = Pick<Container, 'listResources' | 'saveResource' | 'deleteResource'>

export function useResources(deps: ResourceDeps, projectId: string) {
  const resources = ref<Resource[]>([])
  const loading = ref(true)
  const error = ref('')
  const saving = ref(false)

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    try {
      resources.value = await deps.listResources.execute(projectId)
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar os recursos.'))
    } finally {
      loading.value = false
    }
  }

  /** Devolve `true` quando salvou; em erro mantém o formulário aberto com a mensagem. */
  async function save(id: string | null, input: ResourceInput): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.saveResource.execute(projectId, id, input)
      resources.value = await deps.listResources.execute(projectId)
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível salvar o recurso.'))
      return false
    } finally {
      saving.value = false
    }
  }

  async function remove(id: string): Promise<boolean> {
    saving.value = true
    error.value = ''
    try {
      await deps.deleteResource.execute(projectId, id)
      resources.value = resources.value.filter((r) => r.id !== id)
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível excluir o recurso.'))
      return false
    } finally {
      saving.value = false
    }
  }

  return { resources, loading, error, saving, load, save, remove }
}
