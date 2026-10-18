/**
 * Converte o Markdown simples que a IA devolve (títulos, listas, tabelas, negrito, itálico, código e blocos de código) em HTML.
 * Todo o texto é escapado ANTES de qualquer marcação, então o resultado é seguro para v-html mesmo com conteúdo hostil.
 */
const escapeHtml = (s: string) => s.replace(/&/g, '&amp;').replace(/</g, '&lt;').replace(/>/g, '&gt;').replace(/"/g, '&quot;').replace(/'/g, '&#39;')

function inline(text: string): string {
  return escapeHtml(text)
    .replace(/`([^`]+)`/g, '<code>$1</code>')
    .replace(/\*\*([^*]+)\*\*/g, '<strong>$1</strong>')
    .replace(/(^|[^*\w])\*([^*\s][^*]*)\*(?!\w)/g, '$1<em>$2</em>')
}

/** Resposta inteira embrulhada em ```markdown … ```: o embrulho sai, o conteúdo fica. */
const WRAPPER = /^```(?:markdown|md)[ \t]*\n([\s\S]*?)\n?```[ \t]*$/i
const FENCE_OPEN = /^\s*```([\w+#.-]*)\s*$/
const FENCE_CLOSE = /^\s*```\s*$/

const cells = (row: string) => row.trim().replace(/^\||\|$/g, '').split('|').map((c) => c.trim())
const isTableSep = (row: string) => /^\s*\|?\s*:?-{2,}:?\s*(\|\s*:?-{2,}:?\s*)*\|?\s*$/.test(row)

export function renderMarkdown(source: string): string {
  let text = source.replace(/\r\n?/g, '\n').trim()
  const wrapped = WRAPPER.exec(text)
  if (wrapped) text = wrapped[1]
  const lines = text.split('\n')
  const out: string[] = []
  let i = 0

  while (i < lines.length) {
    const line = lines[i]
    if (!line.trim()) { i++; continue }

    const fence = FENCE_OPEN.exec(line)
    if (fence) {
      const code: string[] = []
      i++
      while (i < lines.length && !FENCE_CLOSE.test(lines[i])) code.push(lines[i++])
      i++ // fecha a cerca
      const lang = fence[1].toLowerCase()
      out.push(`<pre class="md-code"${lang ? ` data-lang="${escapeHtml(lang)}"` : ''}><code>${escapeHtml(code.join('\n'))}</code></pre>`)
      continue
    }

    const heading = /^(#{1,4})\s+(.*)$/.exec(line)
    if (heading) { out.push(`<h${heading[1].length + 1}>${inline(heading[2])}</h${heading[1].length + 1}>`); i++; continue }

    if (/^\s*(-{3,}|\*{3,})\s*$/.test(line)) { out.push('<hr>'); i++; continue }

    if (line.includes('|') && i + 1 < lines.length && isTableSep(lines[i + 1])) {
      const head = cells(line)
      i += 2
      const body: string[][] = []
      while (i < lines.length && lines[i].includes('|') && lines[i].trim()) body.push(cells(lines[i++]))
      out.push(`<div class="md-table"><table><thead><tr>${head.map((c) => `<th>${inline(c)}</th>`).join('')}</tr></thead><tbody>${body.map((r) => `<tr>${r.map((c) => `<td>${inline(c)}</td>`).join('')}</tr>`).join('')}</tbody></table></div>`)
      continue
    }

    const list = /^(\s*)([-*]|\d+[.)])\s+/.exec(line)
    if (list) {
      const ordered = /\d/.test(list[2])
      const items: string[] = []
      while (i < lines.length) {
        const m = /^(\s*)([-*]|\d+[.)])\s+(.*)$/.exec(lines[i])
        if (!m || /\d/.test(m[2]) !== ordered) break
        let text = m[3]
        i++
        while (i < lines.length && /^\s{2,}\S/.test(lines[i]) && !/^\s*([-*]|\d+[.)])\s+/.test(lines[i])) text += ' ' + lines[i++].trim()
        items.push(`<li>${inline(text)}</li>`)
      }
      out.push(`<${ordered ? 'ol' : 'ul'}>${items.join('')}</${ordered ? 'ol' : 'ul'}>`)
      continue
    }

    const para: string[] = [line.trim()]
    i++
    while (i < lines.length && lines[i].trim() && !FENCE_OPEN.test(lines[i]) && !/^(#{1,4}\s|\s*([-*]|\d+[.)])\s+|\s*(-{3,}|\*{3,})\s*$)/.test(lines[i]) && !(lines[i].includes('|') && i + 1 < lines.length && isTableSep(lines[i + 1]))) para.push(lines[i++].trim())
    out.push(`<p>${para.map(inline).join('<br>')}</p>`)
  }
  return out.join('\n')
}

/** Pedaço da resposta: HTML já seguro (texto, tabelas, código) ou o código-fonte de um diagrama Mermaid. */
export type MarkdownPart = { kind: 'html'; html: string } | { kind: 'mermaid'; code: string }

/** Primeira linha que identifica um diagrama Mermaid (tipo do diagrama). */
const DIAGRAM_START = /^\s*(flowchart|graph)\s+(TB|TD|BT|RL|LR)\b|^\s*(sequenceDiagram|classDiagram(-v2)?|stateDiagram(-v2)?|erDiagram|gantt|journey|gitGraph|mindmap|timeline|quadrantChart|requirementDiagram|C4Context|C4Container|C4Component|C4Dynamic|C4Deployment|sankey-beta|xychart-beta|block-beta|architecture-beta)\b|^\s*pie(\s+(showData|title\b).*)?\s*$/

/** O bloco é um diagrama quando a cerca é ```mermaid ou quando a primeira linha de conteúdo é o início de um diagrama. */
export function isMermaid(lang: string, code: string): boolean {
  if (lang.toLowerCase() === 'mermaid') return code.trim().length > 0
  const first = code.split('\n').find((l) => l.trim() && !l.trim().startsWith('%%'))
  return !!first && DIAGRAM_START.test(first)
}

/**
 * Divide a resposta em trechos de texto (renderizados por {@link renderMarkdown}) e diagramas Mermaid, que a tela desenha com um componente próprio.
 * Reconhece diagramas em cercas (```mermaid ou qualquer cerca que comece com um tipo de diagrama) e também soltos no texto,
 * como "flowchart LR" seguido das linhas do diagrama até a próxima linha em branco.
 */
export function splitMarkdown(source: string): MarkdownPart[] {
  let text = source.replace(/\r\n?/g, '\n').trim()
  const wrapped = WRAPPER.exec(text)
  if (wrapped) text = wrapped[1]
  const lines = text.split('\n')

  const parts: MarkdownPart[] = []
  let buffer: string[] = []
  const flush = () => {
    const chunk = buffer.join('\n')
    if (chunk.trim()) parts.push({ kind: 'html', html: renderMarkdown(chunk) })
    buffer = []
  }

  let i = 0
  while (i < lines.length) {
    const fence = FENCE_OPEN.exec(lines[i])
    if (fence) {
      const start = i
      const code: string[] = []
      i++
      while (i < lines.length && !FENCE_CLOSE.test(lines[i])) code.push(lines[i++])
      const closed = i < lines.length
      i++ // fecha a cerca
      if (isMermaid(fence[1], code.join('\n'))) {
        flush()
        parts.push({ kind: 'mermaid', code: code.join('\n').trim() })
      } else {
        buffer.push(...lines.slice(start, closed ? i : lines.length))
      }
      continue
    }
    if (DIAGRAM_START.test(lines[i]) && (i === 0 || !lines[i - 1].trim())) {
      const code: string[] = []
      while (i < lines.length && lines[i].trim() && !FENCE_OPEN.test(lines[i]) && !/^#{1,4}\s/.test(lines[i])) code.push(lines[i++])
      // um diagrama de verdade tem pelo menos uma linha além do tipo (evita confundir um parágrafo que começa com "graph LR")
      if (code.length > 1) { flush(); parts.push({ kind: 'mermaid', code: code.join('\n').trim() }); continue }
      buffer.push(...code)
      continue
    }
    buffer.push(lines[i++])
  }
  flush()
  return parts
}
