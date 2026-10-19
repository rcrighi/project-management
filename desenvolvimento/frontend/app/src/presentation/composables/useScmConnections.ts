import { ref } from 'vue'
import type { ScmConnection, ScmConnectionInput, ScmTestResult } from '@/domain/sourceControl/ScmConnection'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type ScmDeps = Pick<Container, 'listScmConnections' | 'saveScmConnection' | 'deleteScmConnection' | 'testScmConnection'>

export function useScmConnections(deps: ScmDeps) {
  const connections = ref<ScmConnection[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  const notice = ref('')
  const testing = ref<string | null>(null)
  const results = ref<Record<string, ScmTestResult>>({})

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    error.value = ''
    try {
      connections.value = await deps.listScmConnections.execute()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar as conexões.'))
    } finally {
      loading.value = false
    }
  }

  async function run(success: string, fallback: string, action: () => Promise<unknown>): Promise<boolean> {
    saving.value = true
    error.value = ''
    notice.value = ''
    try {
      await action()
      connections.value = await deps.listScmConnections.execute()
      notice.value = success
      return true
    } catch (e) {
      error.value = message(e, fallback)
      return false
    } finally {
      saving.value = false
    }
  }

  async function test(id: string) {
    testing.value = id
    try {
      results.value = { ...results.value, [id]: await deps.testScmConnection.execute(id) }
    } catch (e) {
      results.value = { ...results.value, [id]: { ok: false, message: message(e, tl('Falha ao testar a conexão.')), latencyMs: 0, account: null } }
    } finally {
      testing.value = null
    }
  }

  return {
    connections, loading, saving, error, notice, testing, results, load, test,
    save: (editing: ScmConnection | null, input: ScmConnectionInput) => run(tl('Conexão salva.'), tl('Não foi possível salvar a conexão.'), () => deps.saveScmConnection.execute(editing, input)),
    remove: (id: string) => run(tl('Conexão excluída.'), tl('Não foi possível excluir a conexão.'), () => deps.deleteScmConnection.execute(id)),
  }
}
