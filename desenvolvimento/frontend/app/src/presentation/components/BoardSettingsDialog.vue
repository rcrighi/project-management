<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import {
  CATEGORY_HINTS, CATEGORY_LABELS, COLUMN_COLORS, MAX_COLUMNS, MAX_COLUMN_NAME, validateColumns, type ColumnDraft,
} from '@/domain/boards/BoardRules'
import type { BoardColumnDef, BoardStatus } from '@/domain/schedules/Schedule'
const { tr, trn, tl } = useI18n()

interface Row {
  key: number
  id: string | null
  name: string
  color: string
  category: BoardStatus
  wipLimit: number | null
}

interface Removed {
  id: string
  name: string
  cards: number
  /** Coluna que recebe os cards ('' = automático: primeira do mesmo estado). */
  target: string
}

const props = defineProps<{ open: boolean; columns: BoardColumnDef[]; cardCounts: Record<string, number>; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [columns: ColumnDraft[], reassign: Record<string, string>] }>()

let seq = 0
const rows = ref<Row[]>([])
const removed = ref<Removed[]>([])
const localError = ref('')
const categories = Object.keys(CATEGORY_LABELS) as BoardStatus[]

watch(() => props.open, (open) => {
  if (!open) return
  rows.value = props.columns.map((c) => ({ key: ++seq, id: c.id, name: c.name, color: c.color, category: c.category, wipLimit: c.wipLimit }))
  removed.value = []
  localError.value = ''
}, { immediate: true })

const canAdd = computed(() => rows.value.length < MAX_COLUMNS)
/** Colunas existentes que podem receber os cards de uma coluna excluída. */
const targets = computed(() => rows.value.filter((r) => r.id))

function add() {
  if (!canAdd.value) return
  const used = new Set(rows.value.map((r) => r.name.toLowerCase()))
  let n = rows.value.length + 1
  while (used.has(`coluna ${n}`)) n++
  rows.value.push({ key: ++seq, id: null, name: `Coluna ${n}`, color: COLUMN_COLORS[rows.value.length % COLUMN_COLORS.length], category: 'Active', wipLimit: null })
}

function move(index: number, delta: -1 | 1) {
  const target = index + delta
  if (target < 0 || target >= rows.value.length) return
  const copy = [...rows.value]
  ;[copy[index], copy[target]] = [copy[target], copy[index]]
  rows.value = copy
}

function remove(index: number) {
  const [row] = rows.value.splice(index, 1)
  if (row.id) removed.value.push({ id: row.id, name: row.name, cards: props.cardCounts[row.id] ?? 0, target: '' })
}

function undo(r: Removed) {
  const original = props.columns.find((c) => c.id === r.id)
  if (!original) return
  removed.value = removed.value.filter((x) => x.id !== r.id)
  rows.value.push({ key: ++seq, id: original.id, name: original.name, color: original.color, category: original.category, wipLimit: original.wipLimit })
}

const setWip = (row: Row, value: string) => { row.wipLimit = value.trim() === '' ? null : Number(value) }

function submit() {
  localError.value = ''
  const drafts: ColumnDraft[] = rows.value.map((r) => ({ id: r.id, name: r.name, color: r.color, category: r.category, wipLimit: r.wipLimit }))
  try {
    validateColumns(drafts)
  } catch (e) {
    localError.value = e instanceof Error ? e.message : tl('Configuração inválida.')
    return
  }
  const reassign = Object.fromEntries(removed.value.filter((r) => r.target).map((r) => [r.id, r.target]))
  emit('save', drafts, reassign)
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="bs-backdrop" data-test="board-settings" @click.self="emit('close')">
      <form class="bs" novalidate @submit.prevent="submit">
        <header class="bs-head">
          <div>
            <h2>{{ tr('boardSettingsDialog.configurarColunas') }}</h2>
            <p>{{ tr('boardSettingsDialog.definaAsEtapasDoFluxo') }}</p>
          </div>
          <button type="button" class="bs-x" :aria-label="tr('common.fechar')" data-test="settings-close" @click="emit('close')">
            <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
          </button>
        </header>

        <div class="bs-body">
          <div class="bs-cols-head" aria-hidden="true">
            <span /><span>{{ tr('boardSettingsDialog.cor') }}</span><span>{{ tr('common.nome') }}</span><span>{{ tr('boardSettingsDialog.estadoDoCronograma') }}</span><span>{{ tr('boardSettingsDialog.limiteWip') }}</span><span />
          </div>

          <ul class="bs-list">
            <li v-for="(row, i) in rows" :key="row.key" class="bs-row" data-test="column-row">
              <span class="bs-order">
                <button type="button" class="icon" :title="tr('boardSettingsDialog.moverParaAEsquerda')" data-test="col-up" :disabled="i === 0" @click="move(i, -1)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M18 15l-6-6-6 6" /></svg>
                </button>
                <button type="button" class="icon" :title="tr('boardSettingsDialog.moverParaADireita')" data-test="col-down" :disabled="i === rows.length - 1" @click="move(i, 1)">
                  <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M6 9l6 6 6-6" /></svg>
                </button>
              </span>

              <span class="bs-color">
                <input v-model="row.color" type="color" class="swatch" data-test="col-color" :aria-label="tr('boardSettingsDialog.corDaColunaName', { name: row.name })" />
                <span class="palette">
                  <button v-for="c in COLUMN_COLORS" :key="c" type="button" class="dot" :class="{ 'is-on': row.color.toLowerCase() === c }" :style="{ background: c }" :aria-label="`Usar a cor ${c}`" @click="row.color = c" />
                </span>
              </span>

              <input v-model="row.name" class="bs-input" data-test="col-name" :maxlength="MAX_COLUMN_NAME" :placeholder="tr('boardSettingsDialog.nomeDaColuna')" :aria-label="tr('boardSettingsDialog.nomeDaColunaN', { n: i + 1 })" />

              <select v-model="row.category" class="bs-input bs-select" data-test="col-category" :title="CATEGORY_HINTS[row.category]" :aria-label="tr('boardSettingsDialog.estadoDoCronograma')">
                <option v-for="c in categories" :key="c" :value="c">{{ CATEGORY_LABELS[c] }}</option>
              </select>

              <input :value="row.wipLimit ?? ''" class="bs-input bs-wip" data-test="col-wip" type="number" min="1" max="99" placeholder="—" :aria-label="tr('boardSettingsDialog.limiteDeItens')" @input="setWip(row, ($event.target as HTMLInputElement).value)" />

              <button type="button" class="icon icon--danger" :title="tr('boardSettingsDialog.excluirColuna')" data-test="col-delete" @click="remove(i)">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
              </button>
              <p class="bs-hint">{{ CATEGORY_HINTS[row.category] }}</p>
            </li>
          </ul>

          <button type="button" class="bs-add" data-test="col-add" :disabled="!canAdd" @click="add">
            <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round" stroke-linejoin="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
            {{ tr('boardSettingsDialog.adicionarColuna') }} <small>({{ rows.length }}/{{ MAX_COLUMNS }})</small>
          </button>

          <ul v-if="removed.length" class="bs-removed" data-test="removed-list">
            <li v-for="r in removed" :key="r.id" data-test="removed-row">
              <span class="bs-removed-name"><s>{{ r.name }}</s> {{ tr('boardSettingsDialog.seraExcluida') }}</span>
              <label v-if="r.cards" class="bs-move">
                {{ trn('boardSettingsDialog.moveCards', r.cards) }}
                <select v-model="r.target" class="bs-input bs-select" data-test="removed-target">
                  <option value="">{{ tr('boardSettingsDialog.automaticoMesmoEstado') }}</option>
                  <option v-for="t in targets" :key="t.key" :value="t.id!">{{ t.name }}</option>
                </select>
              </label>
              <button type="button" class="bs-undo" data-test="col-undo" @click="undo(r)">{{ tr('boardSettingsDialog.desfazer') }}</button>
            </li>
          </ul>

          <p class="bs-rule">{{ tr('boardSettingsDialog.oBoardPrecisaTerAo') }} <b>{{ tr('boardSettingsDialog.proposto') }}</b>, <b>{{ tr('boardSettingsDialog.emAndamento') }}</b> e <b>{{ tr('boardSettingsDialog.concluido') }}</b>{{ tr('boardSettingsDialog.oLimiteWipApenasAvisa') }}</p>
          <p v-if="localError || error" class="bs-erro" role="alert" data-test="settings-error">{{ localError || error }}</p>
        </div>

        <footer class="bs-foot">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="settings-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar configuração') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.bs-backdrop { position: fixed; inset: 0; z-index: 70; display: flex; justify-content: flex-end; background-color: #15151580; backdrop-filter: blur(3px); }
.bs { display: flex; flex-direction: column; width: 48rem; max-width: 100%; height: 100%; background: var(--c-surface); box-shadow: -20px 0 50px -20px #00000066; animation: bs-in 0.22s var(--ease); }
@keyframes bs-in { from { transform: translateX(2rem); opacity: 0; } }
.bs-head { display: flex; align-items: flex-start; justify-content: space-between; gap: 1rem; padding: 1.25rem 1.5rem 1rem; border-bottom: 1px solid var(--c-border); }
.bs-head h2 { margin: 0; font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; color: var(--c-ink); }
.bs-head p { margin: 0.2rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.bs-x { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: var(--radius-sm); }
.bs-x:hover { background: var(--c-surface-3); }
.bs-body { display: flex; flex: 1; flex-direction: column; gap: 0.9rem; padding: 1rem 1.5rem; overflow-y: auto; }
.bs-cols-head, .bs-row { display: grid; grid-template-columns: 2.4rem 5.6rem minmax(0, 1fr) 11rem 5.2rem 2rem; align-items: center; gap: 0.6rem; }
.bs-cols-head { padding: 0 0.75rem; font-size: 0.68rem; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: var(--c-text-faint); }
.bs-list { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.bs-row { padding: 0.65rem 0.75rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.bs-row:focus-within { border-color: var(--c-primary-200); box-shadow: 0 0 0 3px #6e3f7510; }
.bs-order { display: inline-flex; flex-direction: column; gap: 2px; }
.icon { display: inline-flex; align-items: center; justify-content: center; width: 1.5rem; height: 1.2rem; padding: 0; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 5px; }
.icon:hover:not(:disabled) { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.icon:disabled { cursor: not-allowed; opacity: 0.35; }
.icon--danger { width: 2rem; height: 2rem; color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.icon--danger:hover:not(:disabled) { color: var(--c-danger); background: var(--c-danger-bg); border-color: var(--c-danger); }
.bs-color { position: relative; display: inline-flex; align-items: center; }
.swatch { width: 2.2rem; height: 2.2rem; padding: 0; cursor: pointer; background: none; border: 2px solid var(--c-surface); border-radius: 50%; box-shadow: 0 0 0 1px var(--c-border-strong); appearance: none; }
.swatch::-webkit-color-swatch-wrapper { padding: 0; }
.swatch::-webkit-color-swatch { border: none; border-radius: 50%; }
.swatch::-moz-color-swatch { border: none; border-radius: 50%; }
.palette { position: absolute; top: calc(100% + 0.35rem); left: 0; z-index: 5; display: none; gap: 0.35rem; padding: 0.45rem 0.55rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); box-shadow: var(--shadow-md); }
.bs-color:hover .palette, .bs-color:focus-within .palette { display: flex; }
.dot { width: 1.15rem; height: 1.15rem; padding: 0; cursor: pointer; border: 2px solid #fff; border-radius: 50%; box-shadow: 0 0 0 1px var(--c-border-strong); }
.dot.is-on { box-shadow: 0 0 0 2px var(--c-primary); }
.bs-input { box-sizing: border-box; width: 100%; padding: 0.5rem 0.65rem; font: inherit; font-size: var(--fs-sm); color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.bs-input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.bs-select { padding-right: 1.9rem; appearance: none; cursor: pointer; background-image: url("data:image/svg+xml,%3Csvg xmlns='http://www.w3.org/2000/svg' width='14' height='14' viewBox='0 0 24 24' fill='none' stroke='%236a7178' stroke-width='2.5' stroke-linecap='round' stroke-linejoin='round'%3E%3Cpath d='M6 9l6 6 6-6'/%3E%3C/svg%3E"); background-repeat: no-repeat; background-position: right 0.6rem center; }
.bs-wip { text-align: center; }
.bs-hint { grid-column: 3 / 6; margin: 0; font-size: 0.7rem; color: var(--c-text-faint); }
.bs-add { display: inline-flex; align-items: center; justify-content: center; gap: 0.45rem; padding: 0.65rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-primary); cursor: pointer; background: transparent; border: 1.5px dashed var(--c-primary-200); border-radius: var(--radius-md); }
.bs-add:hover:not(:disabled) { background: var(--c-primary-50); border-color: var(--c-primary); }
.bs-add:disabled { cursor: not-allowed; opacity: 0.5; }
.bs-add small { color: var(--c-text-faint); font-weight: 500; }
.bs-removed { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.bs-removed li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.6rem 1rem; padding: 0.6rem 0.8rem; font-size: var(--fs-sm); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.bs-removed-name { flex: 1 1 10rem; color: var(--c-danger); }
.bs-move { display: inline-flex; align-items: center; gap: 0.5rem; color: var(--c-text); }
.bs-move .bs-input { width: 13rem; }
.bs-undo { padding: 0; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-primary); text-decoration: underline; cursor: pointer; background: none; border: none; }
.bs-rule { margin: 0; font-size: var(--fs-xs); line-height: 1.5; color: var(--c-text-muted); }
.bs-erro { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-sm); }
.bs-foot { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.5rem; background: var(--c-surface-2); border-top: 1px solid var(--c-border); }
@media (max-width: 760px) { .bs-cols-head { display: none; } .bs-row { grid-template-columns: 2.4rem 2.4rem minmax(0, 1fr) 2rem; } .bs-category, .bs-wip, .bs-select { grid-column: 3 / 5; } .bs-hint { grid-column: 1 / -1; } }
</style>
