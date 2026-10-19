import { computed, ref, watch } from 'vue'
import type { AiAccount, AiModels } from '@/domain/ai/AiAccount'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

const KEY = 'kronyx.ai.selection'

interface Saved { accountId: string | null; models: Record<string, string> }

function read(): Saved {
  try {
    const v = JSON.parse(localStorage.getItem(KEY) ?? '')
    return { accountId: typeof v.accountId === 'string' ? v.accountId : null, models: typeof v.models === 'object' && v.models ? v.models : {} }
  } catch {
    return { accountId: null, models: {} }
  }
}

/** Escolha da conta de IA e do modelo na tela do Assistente; a seleção é lembrada neste navegador. */
export function useAiAssistant(deps: Pick<Container, 'listAiAccounts' | 'listAiModels'>) {
  const saved = read()
  const accounts = ref<AiAccount[]>([])
  const loading = ref(true)
  const error = ref('')
  const accountId = ref<string | null>(saved.accountId)
  const model = ref('')
  const modelsInfo = ref<AiModels | null>(null)
  const modelsLoading = ref(false)
  const remembered = ref<Record<string, string>>(saved.models)

  const active = computed(() => accounts.value.filter((a) => a.active))
  const account = computed(() => active.value.find((a) => a.id === accountId.value) ?? null)

  function persist() {
    try { localStorage.setItem(KEY, JSON.stringify({ accountId: accountId.value, models: remembered.value })) } catch { /* sem persistência */ }
  }

  async function load() {
    loading.value = true
    error.value = ''
    try {
      accounts.value = await deps.listAiAccounts.execute()
      // Mantém a escolha anterior se ainda existir; senão usa a conta padrão (ou a primeira ativa).
      if (!active.value.some((a) => a.id === accountId.value)) accountId.value = (active.value.find((a) => a.isDefault) ?? active.value[0])?.id ?? null
    } catch (e) {
      error.value = e instanceof Error ? e.message : tl('Não foi possível carregar as contas de IA.')
    } finally {
      loading.value = false
    }
  }

  async function loadModels() {
    const current = account.value
    modelsInfo.value = null
    model.value = ''
    if (!current) return
    modelsLoading.value = true
    try {
      const info = await deps.listAiModels.execute(current.id)
      if (account.value?.id !== current.id) return // a conta mudou durante a consulta
      modelsInfo.value = info
      const want = remembered.value[current.id]
      model.value = want && (info.models.includes(want) || want.length > 0) ? want : (info.defaultModel ?? info.models[0] ?? '')
    } catch (e) {
      if (account.value?.id === current.id) modelsInfo.value = { models: current.model ? [current.model] : [], defaultModel: current.model, source: 'fallback', message: e instanceof Error ? e.message : tl('Não foi possível listar os modelos.') }
      model.value = current.model ?? ''
    } finally {
      if (account.value?.id === current.id) modelsLoading.value = false
    }
  }

  watch(accountId, () => { persist(); void loadModels() })
  watch(model, (m) => { if (accountId.value && m) { remembered.value = { ...remembered.value, [accountId.value]: m }; persist() } })

  return { accounts: active, allCount: computed(() => accounts.value.length), loading, error, accountId, account, model, modelsInfo, modelsLoading, load, loadModels }
}
