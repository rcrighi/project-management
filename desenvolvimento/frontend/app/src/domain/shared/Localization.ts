/**
 * Ponte de tradução para a camada de domínio. O domínio produz textos em português (rótulos, hints e mensagens de
 * validação); quem renderiza instala aqui, uma única vez, a função que traduz um texto pelo idioma ativo. Sem
 * tradutor instalado (testes, scripts), os textos saem como foram escritos.
 */
type Params = Record<string, string | number | boolean | null | undefined>

let lookup: (text: string) => string = (text) => text

export function setLocalizer(fn: (text: string) => string) {
  lookup = fn
}

/** Traduz um texto fixo; devolve o próprio texto quando não há tradução. */
export function L<T extends string>(text: T): T {
  return lookup(text) as T
}

/** Traduz um modelo com `{nome}` e o preenche com os parâmetros. */
export function LF(template: string, params: Params): string {
  return lookup(template).replace(/\{(\w+)\}/g, (_, k: string) => String(params[k] ?? `{${k}}`))
}

/** Plural simples em português: `1 dia`, `2 dias`. As palavras passam pela tradução. */
export function LP(n: number, one: string, many: string): string {
  return `${n} ${lookup(n === 1 ? one : many)}`
}

/**
 * Envolve uma constante de domínio (rótulos, listas de opções) para que cada texto seja traduzido no momento da
 * leitura — assim a troca de idioma vale sem recarregar. Só strings com tradução cadastrada mudam; ids e cores
 * passam intactos.
 */
export function localized<T>(value: T): T {
  if (typeof value === 'string') return lookup(value) as T
  if (value === null || typeof value !== 'object') return value
  return new Proxy(value as object, {
    get(target, prop, receiver) {
      const v = Reflect.get(target, prop, receiver)
      // Métodos de array (filter, find, map…) rodam sobre o proxy para que os itens devolvidos também sejam traduzidos.
      if (typeof v === 'function') return Array.isArray(target) ? v.bind(receiver) : v.bind(target)
      return localized(v)
    },
  }) as T
}
