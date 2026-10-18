import { flushPromises, mount } from '@vue/test-utils'
import { afterEach, describe, expect, it, vi } from 'vitest'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })
const SAVED = { enabled: true, host: 'smtp.exemplo.com', port: 587, security: 'StartTls', username: 'robo@exemplo.com', hasPassword: true, fromName: 'Kronyx', fromEmail: 'robo@exemplo.com' }

describe('NotificationsPanel', () => {
  afterEach(() => { vi.unstubAllGlobals() })

  async function open(initial: Record<string, unknown> | null = SAVED, testReply: unknown = { sent: true, message: 'E-mail de teste enviado para a@b.com.' }) {
    const calls: { method: string; url: string; body?: Record<string, unknown> }[] = []
    let current = initial
    vi.stubGlobal('fetch', vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
      const method = init?.method ?? 'GET'
      if (url.endsWith('/test')) { calls.push({ method, url, body: JSON.parse(String(init?.body)) }); return json(testReply) }
      if (url.endsWith('/notifications')) {
        if (method === 'GET') return json(current)
        const body = JSON.parse(String(init?.body)) as Record<string, unknown>
        calls.push({ method, url, body })
        current = { enabled: body.enabled, host: body.host, port: body.port, security: body.security, username: body.username, hasPassword: !body.clearPassword && (!!body.password || (current as { hasPassword?: boolean } | null)?.hasPassword === true), fromName: body.fromName, fromEmail: body.fromEmail }
        return json(current)
      }
      return json({})
    }))
    const { default: Panel } = await import('@/presentation/components/NotificationsPanel.vue')
    const w = mount(Panel)
    await flushPromises()
    return { w, calls }
  }
  const field = (w: ReturnType<typeof mount>, sel: string) => w.get(sel).element as HTMLInputElement
  const text = (w: ReturnType<typeof mount>, sel: string) => w.get(sel).text().replace(/\s/g, ' ')

  it('carrega a conta salva, mostra o resumo e não exibe a senha', async () => {
    const { w } = await open()
    expect(field(w, '[data-test=smtp-host]').value).toBe('smtp.exemplo.com')
    expect(field(w, '[data-test=smtp-port]').value).toBe('587')
    expect(field(w, '[data-test=smtp-user]').value).toBe('robo@exemplo.com')
    expect(field(w, '[data-test=smtp-password]').value).toBe('')
    expect(field(w, '[data-test=smtp-password]').placeholder).toContain('senha salva')
    expect(text(w, '[data-test=notif-summary]')).toBe('robo@exemplo.com @ smtp.exemplo.com:587')
    expect(text(w, '[data-test=notif-status]')).toBe('Ativo')
    expect(w.get('[data-test=security-StartTls]').attributes('aria-checked')).toBe('true')
  })

  it('sem conta mostra "Desativado" e os padrões', async () => {
    const { w } = await open({ ...SAVED, enabled: false, host: '', username: '', hasPassword: false, fromName: '', fromEmail: '' })
    expect(text(w, '[data-test=notif-status]')).toBe('Desativado')
    expect(text(w, '[data-test=notif-summary]')).toBe('Nenhuma conta configurada')
  })

  it('um provedor comum preenche servidor, porta e segurança', async () => {
    const { w } = await open({ ...SAVED, host: '', hasPassword: false })
    await w.get('[data-test=preset-zoho]').trigger('click')
    expect(field(w, '[data-test=smtp-host]').value).toBe('smtp.zoho.com')
    expect(field(w, '[data-test=smtp-port]').value).toBe('465')
    expect(w.get('[data-test=security-Ssl]').attributes('aria-checked')).toBe('true')
    expect(w.find('[data-test=preset-note]').exists()).toBe(true)
    await w.get('[data-test=preset-sendgrid]').trigger('click')
    expect(field(w, '[data-test=smtp-user]').value).toBe('robo@exemplo.com') // não sobrescreve usuário já preenchido
  })

  it('trocar a segurança ajusta a porta padrão, mas preserva portas personalizadas', async () => {
    const { w } = await open()
    await w.get('[data-test=security-Ssl]').trigger('click')
    expect(field(w, '[data-test=smtp-port]').value).toBe('465')
    await w.get('[data-test=smtp-port]').setValue(2525)
    await w.get('[data-test=security-StartTls]').trigger('click')
    expect(field(w, '[data-test=smtp-port]').value).toBe('2525')
  })

  it('salva sem enviar a senha quando ela não foi digitada (mantém a guardada)', async () => {
    const { w, calls } = await open()
    await w.get('[data-test=smtp-host]').setValue('smtp.novo.com')
    expect(w.find('[data-test=notif-dirty]').exists()).toBe(true)
    await w.get('[data-test=save-notifications]').trigger('click')
    await flushPromises()

    expect(calls).toHaveLength(1)
    expect(calls[0].method).toBe('PUT')
    expect(calls[0].body).toMatchObject({ host: 'smtp.novo.com', password: '', clearPassword: false, enabled: true })
    expect(text(w, '[data-test=notif-notice]')).toBe('Configurações de notificação salvas.')
    expect(w.find('[data-test=notif-dirty]').exists()).toBe(false)
  })

  it('envia a senha digitada, esconde/mostra e depois não a exibe mais', async () => {
    const { w, calls } = await open({ ...SAVED, hasPassword: false })
    expect(field(w, '[data-test=smtp-password]').type).toBe('password')
    await w.get('[data-test=toggle-password]').trigger('click')
    expect(field(w, '[data-test=smtp-password]').type).toBe('text')
    await w.get('[data-test=smtp-password]').setValue('segredo')
    await w.get('[data-test=save-notifications]').trigger('click')
    await flushPromises()

    expect(calls[0].body).toMatchObject({ password: 'segredo' })
    expect(field(w, '[data-test=smtp-password]').value).toBe('')
    expect(field(w, '[data-test=smtp-password]').placeholder).toContain('senha salva')
  })

  it('remover a senha guardada envia clearPassword', async () => {
    const { w, calls } = await open()
    await w.get('[data-test=clear-password]').trigger('click')
    expect(field(w, '[data-test=smtp-password]').placeholder).toContain('removida')
    await w.get('[data-test=save-notifications]').trigger('click')
    await flushPromises()
    expect(calls[0].body).toMatchObject({ clearPassword: true, password: '' })
  })

  it('recusa dados inválidos sem chamar a API', async () => {
    const { w, calls } = await open()
    await w.get('[data-test=smtp-host]').setValue('')
    await w.get('[data-test=save-notifications]').trigger('click')
    await flushPromises()
    expect(calls).toEqual([])
    expect(text(w, '[data-test=notif-error]')).toBe('Informe o servidor SMTP.')
  })

  it('envia o e-mail de teste com os dados do formulário e mostra o resultado', async () => {
    const { w, calls } = await open()
    await w.get('[data-test=smtp-host]').setValue('smtp.teste.com')
    await w.get('[data-test=test-to]').setValue('a@b.com')
    await w.get('[data-test=send-test]').trigger('click')
    await flushPromises()

    expect(calls[0].url).toContain('/test')
    expect(calls[0].body).toMatchObject({ to: 'a@b.com', settings: { host: 'smtp.teste.com', password: '' } })
    expect(text(w, '[data-test=test-result]')).toContain('E-mail de teste enviado para a@b.com.')
    expect(w.get('[data-test=test-result]').classes()).toContain('np-result--ok')
  })

  it('mostra a falha do envio de teste e valida o destino antes', async () => {
    const { w, calls } = await open(SAVED, { sent: false, message: 'O servidor recusou o usuário ou a senha.' })
    await w.get('[data-test=send-test]').trigger('click')
    await flushPromises()
    expect(calls).toEqual([])
    expect(text(w, '[data-test=test-result]')).toContain('e-mail de destino válido')

    await w.get('[data-test=test-to]').setValue('a@b.com')
    await w.get('[data-test=send-test]').trigger('click')
    await flushPromises()
    expect(text(w, '[data-test=test-result]')).toContain('recusou o usuário ou a senha')
    expect(w.get('[data-test=test-result]').classes()).toContain('np-result--fail')
  })
})
