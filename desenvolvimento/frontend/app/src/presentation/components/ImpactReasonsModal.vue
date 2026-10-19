<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import { MAX_IMPACT_REASON, type ImpactReason } from '@/domain/impacts/Impact'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; reasons: ImpactReason[]; error?: string; saving?: boolean }>()
const emit = defineEmits<{ close: []; add: [name: string]; update: [id: string, name: string]; remove: [id: string] }>()

const draft = ref('')
const editingId = ref<string | null>(null)
const editName = ref('')
const removingId = ref<string | null>(null)
const query = ref('')

watch(() => props.open, (open) => {
  if (!open) return
  draft.value = ''
  editingId.value = null
  removingId.value = null
  query.value = ''
})

const visible = computed(() => {
  const q = query.value.trim().toLowerCase()
  return q ? props.reasons.filter((r) => r.name.toLowerCase().includes(q)) : props.reasons
})

function add() {
  const name = draft.value.trim()
  if (!name) return
  emit('add', name)
  draft.value = ''
}

function startEdit(r: ImpactReason) {
  removingId.value = null
  editingId.value = r.id
  editName.value = r.name
}

function saveEdit() {
  const name = editName.value.trim()
  if (editingId.value && name) {
    if (name !== props.reasons.find((r) => r.id === editingId.value)?.name) emit('update', editingId.value, name)
    editingId.value = null
  }
}

function confirmRemove(id: string) {
  emit('remove', id)
  removingId.value = null
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="rm-backdrop" data-test="reasons-modal" @click.self="emit('close')" @keydown.esc="emit('close')">
      <div class="rm" role="dialog" aria-modal="true" aria-labelledby="rm-title">
        <button type="button" class="rm-x" :aria-label="tr('common.fechar')" data-test="reasons-close" @click="emit('close')">
          <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
        </button>
        <div class="rm-hero">
          <span id="rm-title" class="rm-title">{{ tr('impactReasonsModal.motivosDeImpacto') }}</span>
          <p class="rm-subtitle">{{ tr('impactReasonsModal.cadastreOsMotivosDoSeu') }}</p>
        </div>

        <div class="rm-body">
          <form class="rm-add" novalidate @submit.prevent="add">
            <input v-model="draft" class="app-field-input" type="text" :maxlength="MAX_IMPACT_REASON" :placeholder="tr('impactReasonsModal.novoMotivoExGreveDe')" data-test="reason-new" />
            <button type="submit" class="app-btn app-btn--primary" :disabled="saving || !draft.trim()" data-test="reason-add">
              <svg width="14" height="14" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round"><path d="M12 5v14" /><path d="M5 12h14" /></svg>
              {{ tr('common.adicionar') }}
            </button>
          </form>

          <p v-if="error" class="rm-erro" role="alert" data-test="reasons-error">{{ error }}</p>

          <div class="rm-listhead">
            <span class="rm-count" data-test="reasons-count">{{ reasons.length }} {{ reasons.length === 1 ? 'motivo' : 'motivos' }}</span>
            <input v-if="reasons.length > 5" v-model="query" class="rm-search" type="search" :placeholder="tr('impactReasonsModal.buscar')" :aria-label="tr('impactReasonsModal.buscarMotivo')" />
          </div>

          <ul v-if="visible.length" class="rm-list">
            <li v-for="r in visible" :key="r.id" class="rm-row" :class="{ 'is-editing': editingId === r.id }" data-test="reason-item">
              <template v-if="editingId === r.id">
                <input v-model="editName" class="app-field-input rm-edit" type="text" :maxlength="MAX_IMPACT_REASON" :aria-label="tr('impactReasonsModal.nomeDoMotivo')" data-test="reason-edit-input" @keydown.enter.prevent="saveEdit" @keydown.esc.stop="editingId = null" />
                <button type="button" class="rm-ic rm-ic--ok" :title="tr('impactReasonsModal.salvar')" :aria-label="tr('impactReasonsModal.salvar')" :disabled="saving || !editName.trim()" data-test="reason-edit-save" @click="saveEdit">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.5" stroke-linecap="round" stroke-linejoin="round"><path d="M20 6 9 17l-5-5" /></svg>
                </button>
                <button type="button" class="rm-ic" :title="tr('common.cancelar')" :aria-label="tr('common.cancelar')" @click="editingId = null">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg>
                </button>
              </template>
              <template v-else-if="removingId === r.id">
                <span class="rm-name">{{ tr('impactReasonsModal.removerName', { name: r.name }) }}</span>
                <button type="button" class="rm-chip rm-chip--danger" :disabled="saving" data-test="reason-remove-confirm" @click="confirmRemove(r.id)">{{ tr('impactReasonsModal.remover') }}</button>
                <button type="button" class="rm-chip" data-test="reason-remove-cancel" @click="removingId = null">{{ tr('impactReasonsModal.manter') }}</button>
              </template>
              <template v-else>
                <span class="rm-dot" aria-hidden="true" />
                <span class="rm-name" data-test="reason-name">{{ r.name }}</span>
                <button type="button" class="rm-ic" :title="tr('common.editar')" :aria-label="`Editar ${r.name}`" data-test="reason-edit" @click="startEdit(r)">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg>
                </button>
                <button type="button" class="rm-ic rm-ic--del" :title="tr('impactReasonsModal.remover')" :aria-label="`Remover ${r.name}`" data-test="reason-remove" @click="removingId = r.id">
                  <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg>
                </button>
              </template>
            </li>
          </ul>
          <p v-else class="rm-empty" data-test="reasons-empty">{{ reasons.length ? tl('Nenhum motivo encontrado.') : tl('Nenhum motivo próprio ainda. Adicione o primeiro acima.') }}</p>
          <p class="rm-note">{{ tr('impactReasonsModal.osMotivosPadraoDoSistema') }}</p>
        </div>

        <div class="rm-footer">
          <button type="button" class="app-btn app-btn--outline" data-test="reasons-done" @click="emit('close')">{{ tr('common.concluir') }}</button>
        </div>
      </div>
    </div>
  </Teleport>
</template>

<style scoped>
.rm-backdrop { position: fixed; inset: 0; z-index: 60; display: flex; align-items: center; justify-content: center; padding: 1rem; background-color: #15151580; backdrop-filter: blur(3px); }
.rm { position: relative; display: flex; flex-direction: column; width: 30rem; max-width: calc(100vw - 2rem); max-height: calc(100vh - 2rem); overflow: hidden; background-color: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-lg); box-shadow: var(--shadow-lg); }
.rm-x { position: absolute; top: 0.7rem; right: 0.7rem; z-index: 1; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background-color: #ffffff2e; border: none; border-radius: 50%; }
.rm-x:hover { background-color: #ffffff4d; }
.rm-hero { display: flex; flex-direction: column; gap: 0.35rem; padding: 1.4rem 1.75rem 1.1rem; color: #fff; background: linear-gradient(135deg, #6e3f75 0%, #d6b98c 100%); }
.rm-title { font-size: 1.15rem; font-weight: 800; letter-spacing: -0.01em; }
.rm-subtitle { margin: 0; font-size: 0.83rem; color: #ffffffde; }
.rm-body { display: flex; flex-direction: column; gap: 0.85rem; padding: 1.25rem 1.5rem 0.5rem; overflow-y: auto; }
.rm-add { display: flex; gap: 0.6rem; }
.rm-add .app-field-input { flex: 1; min-width: 0; }
.rm-add .app-btn { display: inline-flex; align-items: center; gap: 0.35rem; white-space: nowrap; }
.rm-erro { margin: 0; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); }
.rm-listhead { display: flex; align-items: center; justify-content: space-between; gap: 0.6rem; }
.rm-count { font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.04em; text-transform: uppercase; color: var(--c-text-muted); }
.rm-search { width: 9rem; padding: 0.3rem 0.7rem; font: inherit; font-size: var(--fs-xs); color: var(--c-text); background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: var(--radius-pill); }
.rm-search:focus { outline: none; box-shadow: var(--ring); }
.rm-list { display: flex; flex-direction: column; gap: 0.4rem; max-height: 18rem; margin: 0; padding: 0; overflow-y: auto; list-style: none; }
.rm-row { display: flex; align-items: center; gap: 0.5rem; min-height: 2.6rem; padding: 0.35rem 0.5rem 0.35rem 0.8rem; background: var(--c-surface-2); border: 1px solid var(--c-border); border-radius: 12px; transition: border-color var(--dur-1) var(--ease), box-shadow var(--dur-1) var(--ease); }
.rm-row:hover { border-color: var(--c-primary); }
.rm-row.is-editing { border-color: var(--c-primary); box-shadow: var(--ring); }
.rm-dot { flex: none; width: 0.55rem; height: 0.55rem; background: var(--c-primary); border-radius: 50%; }
.rm-name { flex: 1; min-width: 0; overflow: hidden; font-size: var(--fs-sm); font-weight: 600; color: var(--c-text); text-overflow: ellipsis; white-space: nowrap; }
.rm-edit { flex: 1; min-width: 0; padding-block: 0.3rem; }
.rm-ic { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: var(--c-text-muted); cursor: pointer; background: none; border: none; border-radius: 8px; }
.rm-ic:hover { color: var(--c-primary); background: var(--c-primary-50); }
.rm-ic:focus-visible { outline: none; box-shadow: var(--ring); }
.rm-ic:disabled { opacity: 0.4; cursor: not-allowed; }
.rm-ic--ok { color: var(--t-ok-fg); }
.rm-ic--ok:hover { color: var(--t-ok-fg); background: var(--t-ok-bg); }
.rm-ic--del:hover { color: var(--c-danger); background: var(--t-bad-bg); }
.rm-chip { flex: none; padding: 0.3rem 0.8rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-pill); }
.rm-chip--danger { color: #fff; background: var(--c-danger); border-color: var(--c-danger); }
.rm-chip:disabled { opacity: 0.5; cursor: not-allowed; }
.rm-empty { margin: 0; padding: 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-faint); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: 12px; }
.rm-note { margin: 0; font-size: var(--fs-xs); color: var(--c-text-faint); }
.rm-footer { display: flex; justify-content: flex-end; padding: 0.9rem 1.5rem 1.25rem; }
</style>
