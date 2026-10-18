import { flushPromises, mount } from '@vue/test-utils'
import { describe, expect, it, vi } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import type { ProjectNotificationSettings, TaskUpdateReminderResult, TaskUpdateReport } from '@/domain/projectNotifications/ProjectNotificationSettings'
import { ALL_CATEGORIES } from '@/domain/projectNotifications/ProjectNotifications'

const json = (b: unknown, status = 200) => new Response(JSON.stringify(b), { status, headers: { 'Content-Type': 'application/json' } })

const settings = (over: Partial<ProjectNotificationSettings> = {}): ProjectNotificationSettings => ({
  projectId: 'p1', projectName: 'Portal do Cliente', emailEnabled: true, categories: [...ALL_CATEGORIES], dueSoonDays: null, staleDays: null,
  taskUpdateDays: null, defaultDueSoonDays: 3, defaultStaleDays: 7, defaultTaskUpdateDays: 1, lastTaskUpdateReminderOn: null, isDefault: true, updatedAt: null, ...over,
})

const item = (over: Partial<TaskUpdateReport['items'][number]> = {}) => ({
  taskId: 't1', rowNumber: 3, name: 'Integrar gateway', resources: 'Ana', start: '2026-10-19', finish: '2026-10-23', percentComplete: 20, lastUpdate: null, idleWorkdays: 2, ...over,
})
const report = (items = [item()], days = 1, inExecution = 4): TaskUpdateReport => ({ projectId: 'p1', projectName: 'Portal do Cliente', days, items, inExecution })

interface Options {
  initial?: ProjectNotificationSettings; systemEmail?: boolean; failSave?: string
  items?: TaskUpdateReport['items']; inExecution?: number; failPreview?: string
  sendResult?: TaskUpdateReminderResult; failSend?: string
}

async function open(options: Options = {}) {
  let current = options.initial ?? settings()
  const saves: unknown[] = []
  const previewDays: (string | null)[] = []
  let sends = 0
  const fetchMock = vi.fn().mockImplementation(async (url: string, init?: RequestInit) => {
    if (url.includes('/task-updates/send') && init?.method === 'POST') {
      sends++
      if (options.failSend) return json({ detail: options.failSend }, 500)
      return json(options.sendResult ?? { tasks: 1, skipped: false, skipReason: null, recipients: 2, delivered: 2, failed: 0 })
    }
    if (url.includes('/task-updates')) {
      const days = new URL(url, 'http://x').searchParams.get('days')
      previewDays.push(days)
      if (options.failPreview) return json({ detail: options.failPreview }, 500)
      return json(report(options.items ?? [item()], days ? Number(days) : 1, options.inExecution ?? 4))
    }
    if (url.includes('/notification-settings') && init?.method === 'PUT') {
      if (options.failSave) return json({ detail: options.failSave }, 400)
      const body = JSON.parse(String(init.body))
      saves.push(body)
      current = { ...current, ...body, isDefault: false, updatedAt: '2026-10-18T12:00:00Z' }
      return json(current)
    }
    if (url.includes('/notification-settings')) return json(current)
    if (url.includes('/settings/notifications')) return json({ enabled: options.systemEmail ?? true, host: 'smtp', port: 587, security: 'StartTls', username: '', hasPassword: false, fromName: '', fromEmail: 'a@b.com' })
    if (url.includes('/alerts')) return json({ items: [], overdue: 0, dueSoon: 0, stale: 0, dueSoonDays: 3, staleDays: 7 })
    if (url.includes('/public')) return json({ appName: 'Project Management', loginType: 'Single', backgroundImageUrl: null, ssoProviders: [] })
    return json([])
  })
  vi.stubGlobal('fetch', fetchMock)
  const { default: View } = await import('@/presentation/views/ProjectSettingsView.vue')
  const router = createRouter({
    history: createMemoryHistory(),
    routes: [{ path: '/projetos/:id/configuracoes', component: View }, { path: '/projetos/:id/:view', component: { template: '<i/>' } }, { path: '/projetos', component: { template: '<i/>' } }, { path: '/configuracoes', component: { template: '<i/>' } }],
  })
  await router.push('/projetos/p1/configuracoes')
  const w = mount(View, { global: { plugins: [router], stubs: { RouterLink: true } } })
  await flushPromises()
  return { w, router, saves, fetchMock, previewDays, sends: () => sends }
}

describe('Configurações do Projeto', () => {
  it('abre no formato da configuração do sistema, com um único painel "Configuração de notificação"', async () => {
    const { w, fetchMock } = await open()
    expect(fetchMock.mock.calls.some((c) => String(c[0]).includes('/api/projects/p1/notification-settings'))).toBe(true)
    expect(w.findAll('[data-test^=category-]')).toHaveLength(1)
    expect(w.find('[data-test=category-notifications]').text()).toContain('Configuração de notificação')
    expect(w.find('[data-test=panel-title]').text()).toBe('Configuração de notificação')
    expect(w.find('[data-test=project-name]').text()).toBe('Portal do Cliente')
    expect(w.find('[data-test=project-notification-settings]').exists()).toBe(true)
  })

  it('o botão voltar leva à lista de projetos', async () => {
    const { w, router } = await open()
    await w.find('[data-test=back]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos')
  })

  it('mostra o resumo: tudo ativo e os limites de alerta padrão', async () => {
    const { w } = await open()
    expect(w.find('[data-test=ps-state]').text()).toBe('Tudo ativo')
    expect(w.find('[data-test=ps-summary]').text()).toContain('7 de 7 tipos de alteração geram aviso')
    expect(w.find('[data-test=ps-summary]').text()).toContain('3 dias')
    expect(w.findAll('[data-test^=ps-cat-]')).toHaveLength(7)
    expect(w.find('[data-test=ps-save]').attributes('disabled')).toBeDefined() // nada a salvar
    expect(w.find('[data-test=ps-bar]').text()).toContain('configuração padrão')
  })

  it('desmarcar tipos atualiza o resumo, marca alteração pendente e salva só os escolhidos', async () => {
    const { w, saves } = await open()
    await w.find('[data-test=ps-cat-Financial]').trigger('click')
    await w.find('[data-test=ps-cat-Comments]').trigger('click')
    expect(w.find('[data-test=ps-cat-Financial]').attributes('aria-pressed')).toBe('false')
    expect(w.find('[data-test=ps-count]').text()).toBe('5/7')
    expect(w.find('[data-test=ps-state]').text()).toBe('Parcial')
    expect(w.find('[data-test=ps-bar]').text()).toContain('Alterações não salvas')

    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    const sent = saves[0] as { categories: string[]; emailEnabled: boolean }
    expect(sent.emailEnabled).toBe(true)
    expect(sent.categories).toHaveLength(5)
    expect(sent.categories).not.toContain('Financial')
    expect(sent.categories).not.toContain('Comments')
    expect(w.find('[data-test=ps-notice]').text()).toContain('Configuração salva')
    expect(w.find('[data-test=ps-save]').attributes('disabled')).toBeDefined() // sincronizado de novo
  })

  it('pausar os e-mails muda o estado e é enviado', async () => {
    const { w, saves } = await open()
    await w.find('[data-test=ps-email] input').setValue(false)
    expect(w.find('[data-test=ps-state]').text()).toBe('Pausadas')
    expect(w.find('[data-test=ps-summary]').text()).toContain('pausados')
    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(saves[0]).toMatchObject({ emailEnabled: false })
  })

  it('"Limpar" e "Selecionar todos" mexem em todos os tipos de uma vez', async () => {
    const { w } = await open()
    await w.find('[data-test=ps-none]').trigger('click')
    expect(w.find('[data-test=ps-count]').text()).toBe('0/7')
    expect(w.find('[data-test=ps-state]').text()).toBe('Pausadas')
    expect(w.find('[data-test=ps-none]').attributes('disabled')).toBeDefined()
    await w.find('[data-test=ps-all]').trigger('click')
    expect(w.find('[data-test=ps-count]').text()).toBe('7/7')
    expect(w.find('[data-test=ps-all]').attributes('disabled')).toBeDefined()
  })

  it('alertas de prazo: personalizar mostra o ajuste, que respeita os limites e volta ao padrão', async () => {
    const { w, saves } = await open()
    expect(w.find('[data-test=ps-soon-stepper]').exists()).toBe(false)
    await w.find('[data-test=ps-soon-custom]').trigger('click')
    expect((w.find('[data-test=ps-soon-input]').element as HTMLInputElement).value).toBe('3') // começa no padrão
    await w.find('[data-test=ps-soon-inc]').trigger('click')
    await w.find('[data-test=ps-soon-inc]').trigger('click')
    expect((w.find('[data-test=ps-soon-input]').element as HTMLInputElement).value).toBe('5')
    expect(w.find('[data-test=ps-limit-soon]').text()).toContain('5 dias')

    await w.find('[data-test=ps-soon-input]').setValue('99') // acima do limite
    await w.find('[data-test=ps-soon-input]').trigger('change')
    expect((w.find('[data-test=ps-soon-input]').element as HTMLInputElement).value).toBe('30')
    expect(w.find('[data-test=ps-soon-inc]').attributes('disabled')).toBeDefined()

    await w.find('[data-test=ps-stale-custom]').trigger('click')
    await w.find('[data-test=ps-stale-input]').setValue('0')
    await w.find('[data-test=ps-stale-input]').trigger('change')
    expect((w.find('[data-test=ps-stale-input]').element as HTMLInputElement).value).toBe('1')
    expect(w.find('[data-test=ps-summary]').text()).toContain('1 dia sem atualização')

    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(saves[0]).toMatchObject({ dueSoonDays: 30, staleDays: 1 })

    await w.find('[data-test=ps-soon-default]').trigger('click')
    expect(w.find('[data-test=ps-soon-stepper]').exists()).toBe(false)
    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(saves[1]).toMatchObject({ dueSoonDays: null, staleDays: 1 })
  })

  it('descartar volta ao que estava salvo', async () => {
    const { w } = await open({ initial: settings({ categories: ['Tasks'], isDefault: false }) })
    expect(w.find('[data-test=ps-count]').text()).toBe('1/7')
    await w.find('[data-test=ps-cat-Schedule]').trigger('click')
    expect(w.find('[data-test=ps-count]').text()).toBe('2/7')
    await w.find('[data-test=ps-discard]').trigger('click')
    expect(w.find('[data-test=ps-count]').text()).toBe('1/7')
    expect(w.find('[data-test=ps-bar]').text()).toContain('Tudo salvo')
  })

  it('mostra o erro do servidor ao salvar e mantém as alterações', async () => {
    const { w } = await open({ failSave: 'Os dias de antecedência devem estar entre 0 e 30.' })
    await w.find('[data-test=ps-cat-Tasks]').trigger('click')
    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(w.find('[data-test=ps-error]').text()).toContain('entre 0 e 30')
    expect(w.find('[data-test=ps-bar]').text()).toContain('Alterações não salvas')
  })

  it('avisa quando o e-mail do sistema está desativado e leva às configurações', async () => {
    const { w, router } = await open({ systemEmail: false })
    expect(w.find('[data-test=ps-system-off]').text()).toContain('desativado')
    await w.find('[data-test=ps-system-off] button').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/configuracoes')
  })

  it('sem aviso quando o e-mail do sistema está ativo; atalho para os grupos de signatários', async () => {
    const { w, router } = await open({ systemEmail: true })
    expect(w.find('[data-test=ps-system-off]').exists()).toBe(false)
    await w.find('[data-test=ps-groups]').trigger('click')
    await flushPromises()
    expect(router.currentRoute.value.path).toBe('/projetos/p1/notificacoes')
  })
})


describe('Alertas de prazo — Tarefa sem atualização', () => {
  /** Espera a prévia terminar: lista, mensagem de "tudo em dia" ou erro. */
  const waitForPreview = (w: Awaited<ReturnType<typeof open>>['w']) =>
    vi.waitFor(() => expect(w.find('[data-test=ps-preview-list], [data-test=ps-preview-empty], [data-test=ps-preview-error]').exists()).toBe(true))

  it('vem desligado e explica para que serve; ligar mostra o ajuste e a regra', async () => {
    const { w } = await open()
    const card = w.find('[data-test=ps-limit-track]')
    expect(card.find('h6').text()).toBe('Tarefa sem atualização')
    expect(card.text()).toContain('Acompanhe se as atividades estão sendo atualizadas')
    expect(w.find('[data-test=ps-track-stepper]').exists()).toBe(false)
    expect(w.find('[data-test=ps-track-preview]').exists()).toBe(false)

    await w.find('[data-test=ps-track-toggle] input').setValue(true)
    expect((w.find('[data-test=ps-track-input]').element as HTMLInputElement).value).toBe('1') // começa em 1 dia útil
    expect(card.text()).toContain('1 dia útil')
    const rule = w.find('[data-test=ps-track-rule]').text()
    expect(rule).toContain('prevista para começar ontem')
    expect(rule).toContain('Evolução do andamento')
    expect(rule).toContain('Anotação')
    expect(rule).toContain('Impedimento')
    expect(w.find('[data-test=ps-summary]').text()).toContain('atividades sem acompanhamento após 1 dia útil')
    expect(w.find('[data-test=ps-bar]').text()).toContain('Alterações não salvas')
  })

  it('o ajuste respeita 1 a 30 dias úteis e é salvo; desligar salva nulo', async () => {
    const { w, saves } = await open()
    await w.find('[data-test=ps-track-toggle] input').setValue(true)
    expect(w.find('[data-test=ps-track-dec]').attributes('disabled')).toBeDefined()
    await w.find('[data-test=ps-track-inc]').trigger('click')
    await w.find('[data-test=ps-track-inc]').trigger('click')
    expect((w.find('[data-test=ps-track-input]').element as HTMLInputElement).value).toBe('3')
    await w.find('[data-test=ps-track-input]').setValue('99')
    await w.find('[data-test=ps-track-input]').trigger('change')
    expect((w.find('[data-test=ps-track-input]').element as HTMLInputElement).value).toBe('30')
    expect(w.find('[data-test=ps-track-inc]').attributes('disabled')).toBeDefined()
    await w.find('[data-test=ps-track-input]').setValue('0')
    await w.find('[data-test=ps-track-input]').trigger('change')
    expect((w.find('[data-test=ps-track-input]').element as HTMLInputElement).value).toBe('1')
    await w.find('[data-test=ps-track-inc]').trigger('click')

    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(saves[0]).toMatchObject({ taskUpdateDays: 2 })

    await w.find('[data-test=ps-track-toggle] input').setValue(false)
    expect(w.find('[data-test=ps-track-stepper]').exists()).toBe(false)
    await w.find('[data-test=ps-save]').trigger('click')
    await flushPromises()
    expect(saves[1]).toMatchObject({ taskUpdateDays: null })
  })

  it('mostra as atividades que ficariam no alerta com o limite escolhido', async () => {
    const { w, previewDays } = await open({ initial: settings({ taskUpdateDays: 2, isDefault: false }), items: [item(), item({ taskId: 't2', rowNumber: 5, name: 'Homologar', resources: null, lastUpdate: '2026-10-20', idleWorkdays: 1 })], inExecution: 5 })
    await waitForPreview(w)
    expect(previewDays[0]).toBe('2')                                  // consulta com o limite do rascunho
    expect(w.find('[data-test=ps-preview-count]').text()).toBe('2 de 5 em execução')
    const rows = w.findAll('[data-test=ps-preview-item]')
    expect(rows).toHaveLength(2)
    expect(rows[0].text()).toContain('#3 Integrar gateway')
    expect(rows[0].text()).toContain('Ana')
    expect(rows[0].text()).toContain('previsto desde 19/10')
    expect(rows[0].text()).toContain('nunca atualizada')
    expect(rows[0].find('.ps-idle').text()).toContain('2')
    expect(rows[1].text()).toContain('última atualização em 20/10')
    expect(rows[1].find('.ps-idle').text()).toContain('dia útil')
  })

  it('a prévia acompanha o ajuste (com pequena espera) e some ao desligar', async () => {
    const { w, previewDays } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }) })
    await waitForPreview(w)
    await w.find('[data-test=ps-track-inc]').trigger('click')
    await w.find('[data-test=ps-track-inc]').trigger('click')
    await vi.waitFor(() => expect(previewDays.at(-1)).toBe('3'))
    expect(previewDays.filter((d) => d === '2')).toHaveLength(0)      // a espera junta os cliques seguidos
    await w.find('[data-test=ps-track-toggle] input').setValue(false)
    expect(w.find('[data-test=ps-track-preview]').exists()).toBe(false)
  })

  it('tudo acompanhado: mensagem positiva; sem atividades em execução também é dito', async () => {
    const ok = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), items: [], inExecution: 3 })
    await waitForPreview(ok.w)
    expect(ok.w.find('[data-test=ps-preview-empty]').text()).toContain('Todas as atividades em execução estão acompanhadas')
    expect(ok.w.find('[data-test=ps-preview-count]').text()).toBe('0 de 3 em execução')
    const none = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), items: [], inExecution: 0 })
    await waitForPreview(none.w)
    expect(none.w.find('[data-test=ps-preview-empty]').text()).toContain('Nenhuma atividade em execução')
  })

  it('mais de 8 atividades: lista as primeiras e resume o resto', async () => {
    const items = Array.from({ length: 11 }, (_, i) => item({ taskId: `t${i}`, rowNumber: i + 1, name: `Tarefa ${i + 1}` }))
    const { w } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), items, inExecution: 12 })
    await waitForPreview(w)
    expect(w.findAll('[data-test=ps-preview-item]')).toHaveLength(8)
    expect(w.find('.ps-more').text()).toContain('mais 3 atividade(s)')
  })

  it('erro ao consultar as atividades aparece sem derrubar o painel', async () => {
    const { w } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), failPreview: 'Falha no servidor' })
    await waitForPreview(w)
    expect(w.find('[data-test=ps-preview-error]').text()).toContain('Falha no servidor')
    expect(w.find('[data-test=ps-save]').exists()).toBe(true)
  })

  it('enviar lembrete agora: usa a configuração salva e mostra o resultado', async () => {
    const { w, sends } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), sendResult: { tasks: 3, skipped: false, skipReason: null, recipients: 4, delivered: 3, failed: 1 } })
    await waitForPreview(w)
    expect(w.find('[data-test=ps-send]').attributes('disabled')).toBeUndefined()
    await w.find('[data-test=ps-send]').trigger('click')
    await flushPromises()
    expect(sends()).toBe(1)
    const result = w.find('[data-test=ps-send-result]').text()
    expect(result).toContain('3 de 4 destinatário(s)')
    expect(result).toContain('3 atividade(s)')
    expect(result).toContain('1 falharam')
  })

  it('quando o envio é dispensado, explica o motivo', async () => {
    const { w } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), sendResult: { tasks: 2, skipped: true, skipReason: 'Nenhum grupo recebe este tipo de notificação.', recipients: 0, delivered: 0, failed: 0 } })
    await waitForPreview(w)
    await w.find('[data-test=ps-send]').trigger('click')
    await flushPromises()
    expect(w.find('[data-test=ps-send-result]').text()).toContain('Não enviado: Nenhum grupo recebe este tipo de notificação.')
  })

  it('falha no envio é mostrada', async () => {
    const { w } = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), failSend: 'SMTP fora do ar' })
    await waitForPreview(w)
    await w.find('[data-test=ps-send]').trigger('click')
    await flushPromises()
    expect(w.find('[data-test=ps-send-error]').text()).toContain('SMTP fora do ar')
  })

  it('o envio fica bloqueado com alterações não salvas ou sem atividades pendentes', async () => {
    const dirty = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }) })
    await waitForPreview(dirty.w)
    await dirty.w.find('[data-test=ps-track-inc]').trigger('click')
    expect(dirty.w.find('[data-test=ps-send]').attributes('disabled')).toBeDefined()
    expect(dirty.w.find('[data-test=ps-send-blocked]').text()).toContain('Salve a configuração')

    const empty = await open({ initial: settings({ taskUpdateDays: 1, isDefault: false }), items: [], inExecution: 2 })
    await waitForPreview(empty.w)
    expect(empty.w.find('[data-test=ps-send]').attributes('disabled')).toBeDefined()
    expect(empty.w.find('[data-test=ps-send-blocked]').text()).toContain('Nenhuma atividade')
  })
})
