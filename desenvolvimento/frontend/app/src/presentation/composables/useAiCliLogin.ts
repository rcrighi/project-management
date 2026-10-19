import { onBeforeUnmount, ref } from 'vue'
import { isLoginFinished, type AiLoginStatus, type AiProvider } from '@/domain/ai/AiAccount'
import type { Container } from '@/infrastructure/di/container'
import { translateLiteral as tl } from '../i18n'

const POLL_MS = 1500

/** Conduz o login de uma assinatura: inicia, acompanha o andamento e envia o código colado pelo usuário. */
export function useAiCliLogin(deps: Pick<Container, 'aiCliLogin'>, onFinished: () => void) {
  const status = ref<AiLoginStatus | null>(null)
  const provider = ref<AiProvider | null>(null)
  const error = ref('')
  const busy = ref(false)
  let timer: ReturnType<typeof setTimeout> | undefined

  const message = (e: unknown, fallback: string) => (e instanceof Error ? e.message : fallback)
  const stop = () => { if (timer) clearTimeout(timer); timer = undefined }

  async function poll() {
    stop()
    const current = status.value
    if (!current || isLoginFinished(current)) return
    try {
      status.value = await deps.aiCliLogin.get(current.id)
    } catch (e) {
      error.value = message(e, tl('Não foi possível acompanhar o login.'))
      return
    }
    if (isLoginFinished(status.value)) onFinished()
    else timer = setTimeout(poll, POLL_MS)
  }

  async function start(p: AiProvider) {
    stop()
    provider.value = p
    error.value = ''
    status.value = null
    busy.value = true
    try {
      status.value = await deps.aiCliLogin.start(p)
      if (isLoginFinished(status.value)) onFinished()
      else timer = setTimeout(poll, POLL_MS)
    } catch (e) {
      error.value = message(e, tl('Não foi possível iniciar o login.'))
    } finally {
      busy.value = false
    }
  }

  async function submitCode(code: string) {
    if (!status.value) return
    error.value = ''
    busy.value = true
    try {
      status.value = await deps.aiCliLogin.submitCode(status.value.id, code)
      if (isLoginFinished(status.value)) onFinished()
      else { stop(); timer = setTimeout(poll, POLL_MS) }
    } catch (e) {
      error.value = message(e, tl('Não foi possível enviar o código.'))
    } finally {
      busy.value = false
    }
  }

  async function close() {
    stop()
    const current = status.value
    if (current && !isLoginFinished(current)) { try { await deps.aiCliLogin.cancel(current.id) } catch { /* já encerrado */ } }
    status.value = null
    provider.value = null
    error.value = ''
  }

  async function logout(p: AiProvider): Promise<boolean> {
    error.value = ''
    try {
      await deps.aiCliLogin.logout(p)
      onFinished()
      return true
    } catch (e) {
      error.value = message(e, tl('Não foi possível desconectar.'))
      return false
    }
  }

  onBeforeUnmount(stop)
  return { status, provider, error, busy, start, submitCode, close, logout }
}
