import { computed, ref, type App } from 'vue'
import { setLocalizer } from '@/domain/shared/Localization'
import { enMessages } from './locales/en'
import { enScreens } from './locales/screens.en'
import { esScreens } from './locales/screens.es'
import { ptBRScreens } from './locales/screens.pt-BR'
import { esMessages } from './locales/es'
import { ptBRMessages } from './locales/pt-BR'

export type Locale = 'pt-BR' | 'en' | 'es'
export const LOCALES: { code: Locale; label: string; short: string }[] = [
  { code: 'pt-BR', label: 'Português (Brasil)', short: 'PT' },
  { code: 'en', label: 'English', short: 'EN' },
  { code: 'es', label: 'Español', short: 'ES' },
]

const KEY = 'kronyx.locale'
const catalogs: Record<Locale, Record<string, string>> = {
  'pt-BR': { ...ptBRMessages, ...ptBRScreens },
  en: { ...enMessages, ...enScreens },
  es: { ...esMessages, ...esScreens },
}

function isLocale(v: unknown): v is Locale {
  return v === 'pt-BR' || v === 'en' || v === 'es'
}

function read(): Locale {
  try {
    const saved = localStorage.getItem(KEY)
    if (isLocale(saved)) return saved
  } catch {
    // sem acesso ao armazenamento: usa o idioma padrão
  }
  return 'pt-BR'
}

/** Idioma ativo, lembrado entre sessões. O padrão do produto é pt-BR. */
export const locale = ref<Locale>(read())

export function setLocale(next: Locale) {
  locale.value = next
  try {
    localStorage.setItem(KEY, next)
  } catch {
    // preferência vale só na sessão
  }
  if (typeof document !== 'undefined') document.documentElement.lang = next
}

// O domínio escreve seus textos em português; aqui ele passa a ser traduzido pelo idioma ativo.
setLocalizer((text) => catalogs[locale.value]['~' + text] ?? text)

/** Diz se o idioma tem texto cadastrado para a chave (usado para validar a cobertura das traduções). */
export function hasMessage(code: Locale, key: string): boolean {
  return key in catalogs[code]
}

/** Traduz uma chave; cai em pt-BR e, por fim, na própria chave. `{nome}` é substituído pelos parâmetros. */
export function translate(key: string, params?: Record<string, string | number | boolean | null | undefined>): string {
  const text = catalogs[locale.value][key] ?? catalogs['pt-BR'][key] ?? key
  return params ? text.replace(/\{(\w+)\}/g, (_, k: string) => String(params[k] ?? `{${k}}`)) : text
}

/** Plural simples (um/outros): usa `<chave>.one` quando n === 1 e `<chave>.other` nos demais casos; `{n}` recebe o número. */
export function translatePlural(key: string, n: number, params?: Record<string, string | number | boolean | null | undefined>): string {
  return translate(`${key}.${n === 1 ? 'one' : 'other'}`, { n, ...params })
}

/**
 * Traduz um texto que já chega em português (rótulos do domínio, mensagens de erro de validação ou da API):
 * a chave é o próprio texto prefixado por "~". Sem tradução cadastrada, devolve o texto original.
 */
export function translateLiteral<T extends string>(text: T): T {
  if (!text) return text
  return (catalogs[locale.value]['~' + text] ?? text) as T
}

export function useI18n() {
  return { tr: translate, trn: translatePlural, t: translate, tl: translateLiteral, locale, setLocale, locales: LOCALES, dateLocale: computed(() => locale.value) }
}

export const i18n = {
  install(_app: App) {
    if (typeof document !== 'undefined') document.documentElement.lang = locale.value
  },
}
