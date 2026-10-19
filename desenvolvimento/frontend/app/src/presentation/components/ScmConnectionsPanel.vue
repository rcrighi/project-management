<script setup lang="ts">
import { useI18n } from '../i18n'
import { onMounted, ref } from 'vue'
import { scmProviderInfo, type ScmConnection, type ScmConnectionInput } from '@/domain/sourceControl/ScmConnection'
import { container } from '@/infrastructure/di/container'
import { useScmConnections } from '../composables/useScmConnections'
import ConfirmDialog from './ConfirmDialog.vue'
import ScmConnectionModal from './ScmConnectionModal.vue'
const { tr, tl } = useI18n()

const scm = useScmConnections(container)
onMounted(() => { void scm.load() })

const modalOpen = ref(false)
const editing = ref<ScmConnection | null>(null)
const deleting = ref<ScmConnection | null>(null)

function create() { editing.value = null; scm.error.value = ''; modalOpen.value = true }
function edit(c: ScmConnection) { editing.value = c; scm.error.value = ''; modalOpen.value = true }
async function save(input: ScmConnectionInput) {
  if (await scm.save(editing.value, input)) modalOpen.value = false
}
async function confirmDelete() {
  const target = deleting.value
  if (target && (await scm.remove(target.id))) { deleting.value = null; modalOpen.value = false }
}
</script>

<template>
  <div class="scp" data-test="scm-panel">
    <div class="scp-toolbar">
      <p class="scp-help">{{ tr('scmConnectionsPanel.cadastreOsDadosDeConexao') }}</p>
      <button type="button" class="app-btn app-btn--outline" data-test="new-scm-connection" @click="create">{{ tr('scmConnectionsPanel.novaConexao') }}</button>
    </div>

    <p v-if="scm.error.value && !modalOpen" class="scp-erro" role="alert" data-test="scm-list-error">{{ scm.error.value }}</p>
    <p v-if="scm.notice.value" class="scp-ok" role="status" data-test="scm-notice">{{ scm.notice.value }}</p>
    <p v-if="scm.loading.value" class="scp-empty">{{ tr('scmConnectionsPanel.carregandoConexoes') }}</p>

    <p v-else-if="!scm.connections.value.length" class="scp-empty" data-test="no-scm-connections">
      {{ tr('scmConnectionsPanel.nenhumaConexaoCadastradaAdicioneO') }}
    </p>

    <ul v-else class="scp-list">
      <li v-for="c in scm.connections.value" :key="c.id" class="scp-card" :class="{ off: !c.active }" :style="{ '--pc': scmProviderInfo(c.provider).color }" data-test="scm-connection">
        <span class="scp-logo" aria-hidden="true">{{ scmProviderInfo(c.provider).label[0] }}</span>
        <div class="scp-main">
          <div class="scp-title">
            <b>{{ c.name }}</b>
            <span class="scp-tag" :class="c.active ? 'scp-tag--on' : 'scp-tag--off'">{{ c.active ? tl('Ativa') : tl('Inativa') }}</span>
          </div>
          <div class="scp-meta">
            <span>{{ scmProviderInfo(c.provider).label }}</span>
            <span v-if="c.organization">· {{ c.organization }}</span>
            <span v-if="c.username">· {{ c.username }}</span>
            <span v-if="c.baseUrl" class="scp-url" :title="c.baseUrl">· {{ c.baseUrl }}</span>
            <span v-if="c.hasToken" class="scp-key">{{ tr('scmConnectionsPanel.tokenTokenhint', { tokenHint: c.tokenHint }) }}</span>
          </div>
          <p v-if="scm.results.value[c.id]" class="scp-test" :class="scm.results.value[c.id].ok ? 'ok' : 'bad'" role="status" data-test="scm-test-result">
            {{ scm.results.value[c.id].ok ? '✓' : '✕' }} {{ scm.results.value[c.id].message }}
            <small v-if="scm.results.value[c.id].latencyMs">{{ tr('scmConnectionsPanel.nMs', { n: scm.results.value[c.id].latencyMs }) }}</small>
          </p>
        </div>
        <div class="scp-actions">
          <button type="button" class="scp-btn" data-test="test-scm" :disabled="scm.testing.value === c.id" @click="scm.test(c.id)">{{ scm.testing.value === c.id ? 'Testando…' : tl('Testar') }}</button>
          <button type="button" class="scp-icon" :title="tr('common.editar')" :aria-label="tr('common.editar')" data-test="edit-scm" @click="edit(c)"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg></button>
          <button type="button" class="scp-icon scp-icon--del" :title="tr('common.excluir')" :aria-label="tr('common.excluir')" data-test="delete-scm" @click="deleting = c"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg></button>
        </div>
      </li>
    </ul>

    <ScmConnectionModal :open="modalOpen" :connection="editing" :saving="scm.saving.value" :error="scm.error.value" @close="modalOpen = false" @save="save" @delete="deleting = editing" />
    <ConfirmDialog :open="deleting !== null" :message="tr('scmConnectionsPanel.excluirAConexaoQuotName', { name: deleting?.name })" detail="O token cadastrado será apagado e não poderá ser recuperado." :busy="scm.saving.value" @cancel="deleting = null" @confirm="confirmDelete" />
  </div>
</template>

<style scoped>
.scp { display: flex; flex-direction: column; gap: 1rem; }
.scp-toolbar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; }
.scp-help { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.scp-erro { margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.scp-ok { margin: 0; padding: 0.55rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-success); background: var(--c-success-bg); border-radius: var(--radius-md); }
.scp-empty { margin: 0; padding: 2rem 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: var(--radius-lg); }
.scp-list { display: flex; flex-direction: column; gap: 0.6rem; margin: 0; padding: 0; list-style: none; }
.scp-card { --pc: #6e3f75; display: flex; align-items: center; gap: 0.9rem; padding: 0.8rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 4px solid var(--pc); border-radius: var(--radius-md); box-shadow: var(--shadow-xs); transition: box-shadow var(--dur-2) var(--ease), transform var(--dur-2) var(--ease); }
.scp-card:hover { box-shadow: var(--shadow-md); transform: translateY(-1px); }
.scp-card.off { opacity: 0.65; }
.scp-logo { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.4rem; height: 2.4rem; font-weight: 800; color: #fff; background: var(--pc); border-radius: 10px; box-shadow: 0 6px 12px -6px var(--pc); }
.scp-main { flex: 1; min-width: 0; }
.scp-title { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.scp-title b { color: var(--c-ink); }
.scp-tag { padding: 0.05rem 0.55rem; font-size: 0.68rem; font-weight: 800; border-radius: var(--radius-pill); }
.scp-tag--on { color: var(--c-success); background: var(--c-success-bg); }
.scp-tag--off { color: var(--c-text-muted); background: var(--c-surface-3); }
.scp-meta { display: flex; flex-wrap: wrap; gap: 0.2rem 0.35rem; font-size: var(--fs-xs); color: var(--c-text-muted); }
.scp-url { max-width: 18rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.scp-key { font-family: var(--font-mono); }
.scp-test { margin: 0.35rem 0 0; font-size: var(--fs-xs); font-weight: 600; }
.scp-test small { margin-left: 0.4rem; font-weight: 400; opacity: 0.7; }
.scp-test.ok { color: var(--t-ok-fg); }
.scp-test.bad { color: var(--c-danger); }
.scp-actions { display: flex; flex: none; align-items: center; gap: 0.4rem; }
.scp-btn { padding: 0.35rem 0.9rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.scp-btn:hover:not(:disabled) { color: #fff; background: var(--c-primary); }
.scp-btn:disabled { opacity: 0.6; cursor: wait; }
.scp-icon { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); }
.scp-icon:hover { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.scp-icon--del { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.scp-icon--del:hover { color: var(--c-danger); background: var(--c-danger-bg); border-color: var(--c-danger); }
@media (max-width: 640px) { .scp-card { flex-wrap: wrap; } .scp-actions { width: 100%; justify-content: flex-end; } }
</style>
