import { ref } from 'vue'
import type { AiAccount, AiAccountInput, AiCliStatus, AiTestResult } from '@/domain/ai/AiAccount'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

type AiDeps = Pick<Container, 'listAiAccounts' | 'saveAiAccount' | 'deleteAiAccount' | 'testAiAccount' | 'getAiCliStatus'>

export function useAiAccounts(deps: AiDeps) {
  const accounts = ref<AiAccount[]>([])
  const loading = ref(false)
  const saving = ref(false)
  const error = ref('')
  const notice = ref('')
  const testing = ref<string | null>(null)
  const results = ref<Record<string, AiTestResult>>({})
  const cliStatus = ref<AiCliStatus[]>([])
  const cliLoading = ref(false)

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)

  async function load() {
    loading.value = true
    error.value = ''
    try {
      accounts.value = await deps.listAiAccounts.execute()
    } catch (e) {
      error.value = message(e, tl('Não foi possível carregar as contas de IA.'))
    } finally {
      loading.value = false
    }
  }

  async function loadCliStatus() {
    cliLoading.value = true
    try {
      cliStatus.value = await deps.getAiCliStatus.execute()
    } catch {
      cliStatus.value = [] // o painel mostra "indisponível"; a lista de contas continua funcionando
    } finally {
      cliLoading.value = false
    }
  }

  async function run(success: string, fallback: string, action: () => Promise<unknown>): Promise<boolean> {
    saving.value = true
    error.value = ''
    notice.value = ''
    try {
      await action()
      accounts.value = await deps.listAiAccounts.execute() // a conta padrão pode ter mudado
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
      results.value = { ...results.value, [id]: await deps.testAiAccount.execute(id) }
    } catch (e) {
      results.value = { ...results.value, [id]: { ok: false, message: message(e, tl('Falha ao testar a conexão.')), latencyMs: 0, models: [] } }
    } finally {
      testing.value = null
    }
  }

  return {
    accounts, loading, saving, error, notice, testing, results, cliStatus, cliLoading, load, loadCliStatus, test,
    save: (editing: AiAccount | null, input: AiAccountInput) => run(tl('Conta de IA salva.'), tl('Não foi possível salvar a conta.'), () => deps.saveAiAccount.execute(editing, input)),
    remove: (id: string) => run(tl('Conta de IA excluída.'), tl('Não foi possível excluir a conta.'), () => deps.deleteAiAccount.execute(id)),
  }
}
