<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, reactive, watch } from 'vue'
import {
  BEHAVIOR_HINTS, BEHAVIOR_LABELS, NATURE_HINTS, NATURE_LABELS, RECURRENCES, RECURRENCE_LABELS, STATUS_LABELS, expenseTotal, monthlyEquivalent,
  type Expense, type ExpenseBehavior, type ExpenseInput, type ExpenseNature, type ExpenseRecurrence, type ExpenseStatus,
} from '@/domain/expenses/Expense'
import { formatCurrency, parseMoney } from '@/domain/resources/Resource'
import { todayISO } from '@/domain/schedules/dates'
import FormField from './FormField.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; expense: Expense | null; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; save: [input: ExpenseInput] }>()

const form = reactive<{ name: string; nature: ExpenseNature; behavior: ExpenseBehavior; value: string; quantity: string; unit: string; date: string; status: ExpenseStatus; notes: string; recurring: boolean; recurrence: ExpenseRecurrence }>({
  name: '', nature: 'Opex', behavior: 'Fixed', value: '', quantity: '1', unit: '', date: todayISO(), status: 'Planned', notes: '', recurring: false, recurrence: 'Monthly',
})
const money = (v: number) => v.toFixed(2).replace('.', ',')

watch(() => props.open, (open) => {
  if (!open) return
  const e = props.expense
  Object.assign(form, e
    ? { name: e.name, nature: e.nature, behavior: e.behavior, value: money(e.unitValue), quantity: String(e.quantity).replace('.', ','), unit: e.unit, date: e.date, status: e.status, notes: e.notes, recurring: e.isRecurring, recurrence: e.recurrence ?? 'Monthly' }
    : { name: '', nature: 'Opex', behavior: 'Fixed', value: '', quantity: '1', unit: '', date: todayISO(), status: 'Planned', notes: '', recurring: false, recurrence: 'Monthly' })
})

const numbers = computed(() => ({ value: parseMoney(form.value || '0'), quantity: form.behavior === 'Fixed' ? 1 : parseMoney(form.quantity || '0') }))
const total = computed(() => {
  const { value, quantity } = numbers.value
  return Number.isFinite(value) && Number.isFinite(quantity) ? expenseTotal(value, quantity, form.behavior) : 0
})

const monthly = computed(() => (form.behavior === 'Variable' && form.recurring ? monthlyEquivalent(total.value, form.recurrence) : 0))

const submit = () => emit('save', {
  name: form.name, nature: form.nature, behavior: form.behavior, unitValue: numbers.value.value, quantity: numbers.value.quantity,
  unit: form.unit, date: form.date, status: form.status, notes: form.notes,
  isRecurring: form.behavior === 'Variable' && form.recurring, recurrence: form.behavior === 'Variable' && form.recurring ? form.recurrence : null,
})

const natures: ExpenseNature[] = ['Capex', 'Opex']
const behaviors: ExpenseBehavior[] = ['Fixed', 'Variable']
const statuses: ExpenseStatus[] = ['Planned', 'Incurred']
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="xm-backdrop" data-test="expense-modal" @click.self="emit('close')">
      <form class="xm" novalidate @submit.prevent="submit">
        <button type="button" class="xm-x" :aria-label="tr('common.fechar')" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="xm-hero">
          <span class="xm-title">{{ expense ? tl('Editar custo') : tl('Novo custo') }}</span>
          <p class="xm-sub">{{ tr('expenseModal.registreCustosAlemDaMao') }}</p>
          <div class="xm-total" aria-live="polite">
            <span>{{ tr('expenseModal.totalDesteCusto') }}</span><b data-test="expense-total">{{ formatCurrency(total) }}</b>
          </div>
        </div>

        <div class="xm-body">
          <FormField :label="tr('common.descricao')" required>
            <input v-model="form.name" data-test="expense-name" class="app-field-input" type="text" maxlength="150" :placeholder="tr('expenseModal.exLicencasDoBancoDe')" />
          </FormField>

          <div class="xm-seg-group">
            <div>
              <span class="xm-label">{{ tr('common.tipo') }}</span>
              <div class="xm-seg" role="radiogroup" :aria-label="tr('expenseModal.tipoDoCusto')">
                <button v-for="n in natures" :key="n" type="button" role="radio" :aria-checked="form.nature === n" class="xm-seg-btn" :class="[`is-${n.toLowerCase()}`, { on: form.nature === n }]" :data-test="`nature-${n}`" @click="form.nature = n">{{ NATURE_LABELS[n] }}</button>
              </div>
              <small class="xm-hint">{{ NATURE_HINTS[form.nature] }}</small>
            </div>
            <div>
              <span class="xm-label">{{ tr('expenseModal.comportamento') }}</span>
              <div class="xm-seg" role="radiogroup" :aria-label="tr('expenseModal.comportamentoDoCusto')">
                <button v-for="b in behaviors" :key="b" type="button" role="radio" :aria-checked="form.behavior === b" class="xm-seg-btn" :class="{ on: form.behavior === b }" :data-test="`behavior-${b}`" @click="form.behavior = b">{{ BEHAVIOR_LABELS[b] }}</button>
              </div>
              <small class="xm-hint">{{ BEHAVIOR_HINTS[form.behavior] }}</small>
            </div>
          </div>

          <div class="xm-grid" :class="{ 'xm-grid--3': form.behavior === 'Variable' }">
            <FormField :label="form.behavior === 'Fixed' ? tl('Valor (R$)') : tl('Valor unitário (R$)')" required>
              <input v-model="form.value" data-test="expense-value" class="app-field-input" type="text" inputmode="decimal" :placeholder="tr('expenseModal.ex150000')" />
            </FormField>
            <template v-if="form.behavior === 'Variable'">
              <FormField :label="tr('expenseModal.quantidade')" required>
                <input v-model="form.quantity" data-test="expense-quantity" class="app-field-input" type="text" inputmode="decimal" :placeholder="tr('expenseModal.ex10')" />
              </FormField>
              <FormField :label="tr('expenseModal.unidade')">
                <input v-model="form.unit" data-test="expense-unit" class="app-field-input" type="text" maxlength="30" :placeholder="tr('expenseModal.exLicencasMeses')" />
              </FormField>
            </template>
          </div>

          <div v-if="form.behavior === 'Variable'" class="xm-rec" :class="{ on: form.recurring }" data-test="recurring-box">
            <label class="xm-switch">
              <input v-model="form.recurring" type="checkbox" data-test="expense-recurring" />
              <span class="xm-switch-ui" aria-hidden="true" />
              <span class="xm-switch-text"><b>{{ tr('expenseModal.custoRecorrente') }}</b><small>{{ tr('expenseModal.repeteSeComFrequenciaDefinida') }}</small></span>
            </label>
            <div v-if="form.recurring" class="xm-rec-opts">
              <div class="xm-seg xm-seg--wrap" role="radiogroup" :aria-label="tr('expenseModal.recorrencia')">
                <button v-for="r in RECURRENCES" :key="r" type="button" role="radio" :aria-checked="form.recurrence === r" class="xm-seg-btn" :class="{ on: form.recurrence === r }" :data-test="`recurrence-${r}`" @click="form.recurrence = r">{{ RECURRENCE_LABELS[r] }}</button>
              </div>
              <small class="xm-hint" data-test="monthly-hint">{{ tr('expenseModal.oTotalAcimaEO') }} <b>{{ formatCurrency(monthly) }}</b> {{ tr('expenseModal.porMes') }}</small>
            </div>
          </div>

          <div class="xm-grid">
            <FormField :label="tr('expenseModal.data')">
              <input v-model="form.date" data-test="expense-date" class="app-field-input" type="date" />
            </FormField>
            <div>
              <span class="xm-label">{{ tr('common.situacao') }}</span>
              <div class="xm-seg" role="radiogroup" :aria-label="tr('expenseModal.situacaoDoCusto')">
                <button v-for="s in statuses" :key="s" type="button" role="radio" :aria-checked="form.status === s" class="xm-seg-btn" :class="[s === 'Incurred' ? 'is-ok' : '', { on: form.status === s }]" :data-test="`status-${s}`" @click="form.status = s">{{ STATUS_LABELS[s] }}</button>
              </div>
            </div>
          </div>

          <FormField :label="tr('expenseModal.observacoes')">
            <textarea v-model="form.notes" data-test="expense-notes" class="app-field-input xm-notes" rows="2" maxlength="500" :placeholder="tr('expenseModal.fornecedorContratoNumeroDoPedido')" />
          </FormField>
          <p v-if="error" class="xm-erro" role="alert" data-test="expense-error">{{ error }}</p>
        </div>

        <div class="xm-footer">
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn app-btn--primary" data-test="expense-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </div>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.xm-backdrop { position: fixed; inset: 0; z-index: 50; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.xm { position: relative; width: 36rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow-y: auto; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: 20px; box-shadow: var(--shadow-lg); animation: xm-in 0.16s ease-out; }
@keyframes xm-in { from { opacity: 0; transform: translateY(8px) scale(0.98); } to { opacity: 1; transform: none; } }
.xm-x { position: absolute; top: 0.75rem; right: 0.75rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background: #ffffff2e; border: none; border-radius: 50%; }
.xm-x:hover { background: #ffffff4d; }
.xm-hero { display: flex; flex-direction: column; gap: 0.35rem; padding: 1.4rem 1.75rem 1.2rem; color: #fff; background: linear-gradient(135deg, #43234a 0%, #6e3f75 55%, #d6b98c 130%); }
.xm-title { font-size: 1.2rem; font-weight: 800; letter-spacing: -0.01em; }
.xm-sub { margin: 0; font-size: 0.82rem; color: #ffffffd0; }
.xm-total { display: flex; align-items: baseline; justify-content: space-between; gap: 1rem; margin-top: 0.7rem; padding: 0.65rem 0.9rem; background: #ffffff1c; border: 1px solid #ffffff2e; border-radius: 14px; backdrop-filter: blur(6px); }
.xm-total span { font-size: 0.72rem; font-weight: 700; letter-spacing: 0.06em; text-transform: uppercase; color: #ffffffbf; }
.xm-total b { font-size: 1.5rem; font-weight: 800; font-variant-numeric: tabular-nums; }
.xm-body { display: flex; flex-direction: column; gap: 1.05rem; padding: 1.35rem 1.6rem; }
.xm-label { display: block; margin-bottom: var(--space-2); font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); }
.xm-seg-group { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; }
.xm-seg { display: flex; padding: 3px; background: var(--c-surface-3); border-radius: var(--radius-pill); }
.xm-seg-btn { flex: 1; padding: 0.42rem 0.7rem; font: inherit; font-size: var(--fs-sm); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: transparent; border: 0; border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.xm-seg-btn:focus-visible { outline: none; box-shadow: var(--ring); }
.xm-seg-btn.on { color: var(--c-primary); background: var(--c-surface); box-shadow: var(--shadow-xs); }
.xm-seg-btn.on.is-capex { color: #fff; background: linear-gradient(135deg, #3f5fae, #5d7fd0); }
.xm-seg-btn.on.is-opex { color: #fff; background: linear-gradient(135deg, #b8860b, #d6a45c); }
.xm-seg-btn.on.is-ok { color: #fff; background: linear-gradient(135deg, #1f8f5f, #2e9e6b); }
.xm-seg--wrap { flex-wrap: wrap; }
.xm-rec { padding: 0.8rem 0.95rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 14px; transition: border-color var(--dur-1) var(--ease), background-color var(--dur-1) var(--ease); }
.xm-rec.on { background: color-mix(in srgb, #1798b5 8%, var(--c-surface)); border-color: #7cc7d9; }
.xm-rec-opts { display: flex; flex-direction: column; gap: 0.4rem; margin-top: 0.7rem; }
.xm-switch { display: flex; align-items: center; gap: 0.75rem; cursor: pointer; }
.xm-switch input { position: absolute; opacity: 0; pointer-events: none; }
.xm-switch-ui { position: relative; flex: none; width: 2.5rem; height: 1.4rem; background: var(--c-border-strong); border-radius: var(--radius-pill); transition: background-color var(--dur-1) var(--ease); }
.xm-switch-ui::after { content: ''; position: absolute; top: 3px; left: 3px; width: 1.1rem; height: 1.1rem; background: #fff; border-radius: 50%; box-shadow: 0 2px 4px #15151555; transition: transform var(--dur-1) var(--ease); }
.xm-switch input:checked + .xm-switch-ui { background: #1798b5; }
.xm-switch input:checked + .xm-switch-ui::after { transform: translateX(1.1rem); }
.xm-switch input:focus-visible + .xm-switch-ui { box-shadow: var(--ring); }
.xm-switch-text { display: flex; flex-direction: column; line-height: 1.3; }
.xm-switch-text b { font-size: var(--fs-sm); color: var(--c-ink); }
.xm-switch-text small { font-size: 0.74rem; color: var(--c-text-muted); }
.xm-hint { display: block; margin-top: 0.35rem; font-size: 0.74rem; line-height: 1.35; color: var(--c-text-muted); }
.xm-grid { display: grid; grid-template-columns: 1fr 1fr; gap: 1rem; align-items: start; }
.xm-grid--3 { grid-template-columns: 1.3fr 0.8fr 1fr; }
.xm-notes { height: auto; padding-top: 0.5rem; resize: vertical; font-family: inherit; }
.xm-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.xm-footer { display: flex; justify-content: flex-end; gap: 0.75rem; padding: 0.9rem 1.6rem 1.3rem; }
@media (max-width: 600px) { .xm-seg-group, .xm-grid, .xm-grid--3 { grid-template-columns: 1fr; } }
@media (prefers-reduced-motion: reduce) { .xm { animation: none; } }
</style>
