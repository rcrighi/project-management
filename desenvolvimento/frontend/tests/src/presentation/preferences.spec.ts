import { readdirSync, readFileSync, statSync } from 'node:fs'
import { join } from 'node:path'
import { mount } from '@vue/test-utils'
import { afterEach, beforeEach, describe, expect, it } from 'vitest'
import { createMemoryHistory, createRouter } from 'vue-router'
import PreferencesMenu from '@/presentation/components/PreferencesMenu.vue'
import AppShell from '@/presentation/layouts/AppShell.vue'
import { useTheme } from '@/presentation/composables/useTheme'
import { hasMessage, setLocale, translate, locale } from '@/presentation/i18n'
import { enMessages } from '@/presentation/i18n/locales/en'
import { esMessages } from '@/presentation/i18n/locales/es'
import { ptBRMessages } from '@/presentation/i18n/locales/pt-BR'

describe('internacionalização', () => {
  beforeEach(() => { localStorage.clear(); setLocale('pt-BR') })
  afterEach(() => setLocale('pt-BR'))

  it('traduz por idioma, interpola parâmetros e cai em pt-BR/chave quando falta', () => {
    expect(translate('shell.version', { v: '1' })).toBe('Versão: 1')
    setLocale('en')
    expect(translate('shell.version', { v: '1' })).toBe('Version: 1')
    setLocale('es')
    expect(translate('nav.settings')).toBe('Configuración')
    expect(translate('chave.inexistente')).toBe('chave.inexistente')
  })

  it('todos os idiomas têm exatamente as mesmas chaves do catálogo base', () => {
    const base = Object.keys(ptBRMessages).sort()
    expect(Object.keys(enMessages).sort()).toEqual(base)
    expect(Object.keys(esMessages).sort()).toEqual(base)
  })

  it('lembra o idioma escolhido e atualiza o atributo lang', () => {
    setLocale('en')
    expect(localStorage.getItem('kronyx.locale')).toBe('en')
    expect(document.documentElement.lang).toBe('en')
  })

  it('o menu de preferências troca o idioma e a tela do shell acompanha', async () => {
    const router = createRouter({ history: createMemoryHistory(), routes: [{ path: '/', component: AppShell }] })
    const w = mount(AppShell, { global: { plugins: [router], stubs: { RouterLink: { template: '<a><slot /></a>' } } } })
    await w.find('[data-test=prefs-toggle]').trigger('click')
    await w.find('[data-test=locale-en]').trigger('click')
    expect(locale.value).toBe('en')
    expect(w.find('[data-test=logout]').attributes('title')).toBe('Log out')
  })
})

describe('tema claro/escuro', () => {
  beforeEach(() => localStorage.clear())

  it('aplica data-theme no documento e lembra a escolha', () => {
    const { setTheme, resolved } = useTheme()
    setTheme('dark')
    expect(document.documentElement.dataset.theme).toBe('dark')
    expect(resolved.value).toBe('dark')
    expect(localStorage.getItem('kronyx.theme')).toBe('dark')
    setTheme('light')
    expect(document.documentElement.dataset.theme).toBe('light')
  })

  it('o menu de preferências muda o tema', async () => {
    const w = mount(PreferencesMenu)
    await w.find('[data-test=prefs-toggle]').trigger('click')
    await w.find('[data-test=theme-dark]').trigger('click')
    expect(document.documentElement.dataset.theme).toBe('dark')
    useTheme().setTheme('light')
  })
})

describe('cobertura das chaves de tradução', () => {
  const root = join(__dirname, '../../../app/src')
  const sources: string[] = []
  const walk = (dir: string) => {
    for (const name of readdirSync(dir)) {
      const full = join(dir, name)
      if (statSync(full).isDirectory()) { if (name !== 'i18n') walk(full) } else if (/\.(vue|ts)$/.test(name)) sources.push(readFileSync(full, 'utf8'))
    }
  }
  walk(root)
  const code = sources.join('\n')

  it('toda chave usada no código existe em pt-BR, en e es', () => {
    const plain = [...code.matchAll(/\btr\('([\w.]+)'/g)].map((m) => m[1]!)
    const plural = [...code.matchAll(/\btrn\('([\w.]+)'/g)].flatMap((m) => [`${m[1]}.one`, `${m[1]}.other`])
    const literal = [...code.matchAll(/\b(?:tl|L|LF)\('((?:[^'\\]|\\.)*)'/g)].map((m) => `~${m[1]!.replace(/\\'/g, "'")}`)
    for (const l of ['pt-BR', 'en', 'es'] as const) {
      const missing = [...new Set([...plain, ...plural, ...literal])].filter((k) => !hasMessage(l, k))
      expect(missing, `chaves sem texto em ${l}`).toEqual([])
    }
  })
})
