/** Substituto do Mermaid nos testes: devolve um SVG fixo e recusa diagramas marcados como inválidos. */
const mermaid = {
  initialize: (_config: unknown) => {},
  render: async (id: string, code: string) => {
    if (code.includes('INVALID')) throw new Error('Parse error on line 2\nExpecting …')
    return { svg: `<svg data-stub="${id}" role="img"><text>${code.split('\n')[0]}</text></svg>` }
  },
}
export default mermaid
