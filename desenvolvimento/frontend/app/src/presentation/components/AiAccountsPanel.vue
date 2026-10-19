<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, onMounted, ref } from 'vue'
import { AI_PROVIDERS, providerInfo, type AiAccount, type AiAccountInput, type AiProvider } from '@/domain/ai/AiAccount'
import { container } from '@/infrastructure/di/container'
import { useAiAccounts } from '../composables/useAiAccounts'
import { useAiCliLogin } from '../composables/useAiCliLogin'
import AiCliLoginDialog from './AiCliLoginDialog.vue'
import AiAccountModal from './AiAccountModal.vue'
import ConfirmDialog from './ConfirmDialog.vue'
const { tr, tl } = useI18n()

const ai = useAiAccounts(container)
onMounted(() => { void ai.load(); void ai.loadCliStatus() })

const CLI_PROVIDERS = AI_PROVIDERS.filter((p) => p.cli)
const statusOf = (id: string) => ai.cliStatus.value.find((s) => s.provider === id)

const login = useAiCliLogin(container, () => { void ai.loadCliStatus() })
const disconnecting = ref<AiProvider | null>(null)

const modalOpen = ref(false)
const editing = ref<AiAccount | null>(null)
const deleting = ref<AiAccount | null>(null)

const cloud = computed(() => ai.accounts.value.filter((a) => !a.isLocal))
const local = computed(() => ai.accounts.value.filter((a) => a.isLocal))

function create() { editing.value = null; ai.error.value = ''; modalOpen.value = true }
function edit(a: AiAccount) { editing.value = a; ai.error.value = ''; modalOpen.value = true }
async function save(input: AiAccountInput) {
  if (await ai.save(editing.value, input)) modalOpen.value = false
}
async function confirmDelete() {
  const target = deleting.value
  if (target && (await ai.remove(target.id))) { deleting.value = null; modalOpen.value = false }
}
</script>

<template>
  <div class="aip" data-test="ai-panel">
    <div class="aip-toolbar">
      <p class="aip-help">{{ tr('aiAccountsPanel.cadastreAsContasDeIa') }}</p>
      <button type="button" class="app-btn app-btn--outline" data-test="new-ai-account" @click="create">{{ tr('aiAccountsPanel.novaContaDeIa') }}</button>
    </div>

    <p v-if="ai.error.value && !modalOpen" class="aip-erro" role="alert" data-test="ai-list-error">{{ ai.error.value }}</p>
    <p v-if="ai.notice.value" class="aip-ok" role="status" data-test="ai-notice">{{ ai.notice.value }}</p>
    <p v-if="ai.loading.value" class="aip-empty">{{ tr('aiAccountsPanel.carregandoContas') }}</p>

    <p v-else-if="!ai.accounts.value.length" class="aip-empty" data-test="no-ai-accounts">
      {{ tr('aiAccountsPanel.nenhumaContaDeIaCadastrada') }}
    </p>

    <template v-else>
      <template v-for="group in [{ title: tl('Na nuvem'), items: cloud }, { title: 'IA local', items: local }]" :key="group.title">
        <section v-if="group.items.length" class="aip-group">
          <h4>{{ group.title }} <span>{{ group.items.length }}</span></h4>
          <ul class="aip-list">
            <li v-for="a in group.items" :key="a.id" class="aip-card" :class="{ off: !a.active }" :style="{ '--pc': providerInfo(a.provider).color }" data-test="ai-account">
              <span class="aip-logo" aria-hidden="true">{{ providerInfo(a.provider).label[0] }}</span>
              <div class="aip-main">
                <div class="aip-title">
                  <b>{{ a.name }}</b>
                  <span v-if="a.isDefault" class="aip-tag aip-tag--def" data-test="ai-default">{{ tr('aiAccountsPanel.padrao') }}</span>
                  <span v-if="a.authMode === 'Subscription'" class="aip-tag aip-tag--sub" data-test="ai-subscription">{{ tr('aiAccountsPanel.assinatura') }}</span>
                  <span class="aip-tag" :class="a.active ? 'aip-tag--on' : 'aip-tag--off'">{{ a.active ? tl('Ativa') : tl('Inativa') }}</span>
                </div>
                <div class="aip-meta">
                  <span>{{ providerInfo(a.provider).label }}</span>
                  <span v-if="a.model">· {{ a.model }}</span>
                  <span v-if="a.baseUrl" class="aip-url" :title="a.baseUrl">· {{ a.baseUrl }}</span>
                  <span v-if="a.authMode === 'Subscription'">{{ tr('aiAccountsPanel.viaCliN', { n: providerInfo(a.provider).cli?.command }) }}</span>
                  <span v-if="a.hasApiKey" class="aip-key">{{ tr('aiAccountsPanel.chaveApikeyhint', { apiKeyHint: a.apiKeyHint }) }}</span>
                </div>
                <p v-if="ai.results.value[a.id]" class="aip-test" :class="ai.results.value[a.id].ok ? 'ok' : 'bad'" role="status" data-test="ai-test-result">
                  {{ ai.results.value[a.id].ok ? '✓' : '✕' }} {{ ai.results.value[a.id].message }}
                  <small v-if="ai.results.value[a.id].latencyMs">{{ tr('aiAccountsPanel.nMs', { n: ai.results.value[a.id].latencyMs }) }}</small>
                </p>
              </div>
              <div class="aip-actions">
                <button type="button" class="aip-btn" data-test="test-ai" :disabled="ai.testing.value === a.id" @click="ai.test(a.id)">{{ ai.testing.value === a.id ? 'Testando…' : tl('Testar') }}</button>
                <button type="button" class="aip-icon" :title="tr('common.editar')" :aria-label="tr('common.editar')" data-test="edit-ai" @click="edit(a)"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 20h9" /><path d="M16.5 3.5a2.1 2.1 0 0 1 3 3L7 19l-4 1 1-4Z" /></svg></button>
                <button type="button" class="aip-icon aip-icon--del" :title="tr('common.excluir')" :aria-label="tr('common.excluir')" data-test="delete-ai" @click="deleting = a"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M3 6h18" /><path d="M8 6V4h8v2" /><path d="M19 6l-1 14H6L5 6" /></svg></button>
              </div>
            </li>
          </ul>
        </section>
      </template>
    </template>

    <section class="aip-env" data-test="cli-env">
      <header>
        <h4>{{ tr('aiAccountsPanel.ambienteDeAssinaturaCli') }}</h4>
        <button type="button" class="aip-btn" :disabled="ai.cliLoading.value" data-test="cli-refresh" @click="ai.loadCliStatus">{{ ai.cliLoading.value ? 'Verificando…' : tl('Verificar') }}</button>
      </header>
      <p>{{ tr('aiAccountsPanel.paraUsarUmaContaPor') }} <b>{{ tr('aiAccountsPanel.assinatura2') }}</b>{{ tr('aiAccountsPanel.conecteASuaContaUma') }}</p>
      <ul>
        <li v-for="p in CLI_PROVIDERS" :key="p.id" :data-test="`cli-${p.cli!.command}`">
          <span class="aip-logo aip-logo--sm" :style="{ '--pc': p.color }" aria-hidden="true">{{ p.label[0] }}</span>
          <div class="aip-env-main">
            <b>{{ p.cli!.product }}</b>
            <span v-if="ai.cliLoading.value && !statusOf(p.id)" class="aip-env-st">{{ tr('aiAccountsPanel.verificando') }}</span>
            <span v-else-if="statusOf(p.id)?.installed" class="aip-env-st ok">{{ tr('aiAccountsPanel.instaladoN', { n: statusOf(p.id)?.version }) }}</span>
            <span v-else class="aip-env-st bad">{{ tr('aiAccountsPanel.naoInstaladoNoServidorDa') }}</span>
          </div>
          <div class="aip-env-actions">
            <template v-if="statusOf(p.id)?.installed">
              <span v-if="statusOf(p.id)?.loggedIn" class="aip-conn" data-test="cli-connected">{{ tr('aiAccountsPanel.conectado') }}<template v-if="statusOf(p.id)?.account"> · {{ statusOf(p.id)?.account }}</template></span>
              <button v-if="!statusOf(p.id)?.loggedIn" type="button" class="aip-primary" :data-test="`connect-${p.cli!.command}`" @click="login.start(p.id)">{{ tr('aiAccountsPanel.conectarConta') }}</button>
              <button v-else type="button" class="aip-btn" :data-test="`reconnect-${p.cli!.command}`" @click="login.start(p.id)">{{ tr('aiAccountsPanel.reconectar') }}</button>
              <button v-if="statusOf(p.id)?.loggedIn" type="button" class="aip-btn aip-btn--danger" :data-test="`disconnect-${p.cli!.command}`" @click="disconnecting = p.id">{{ tr('aiAccountsPanel.desconectar') }}</button>
            </template>
          </div>
        </li>
      </ul>
      <p class="aip-env-note">{{ tr('aiAccountsPanel.aConexaoFicaGuardadaEm') }} <b>{{ tr('aiAccountsPanel.assinatura') }}</b> {{ tr('aiAccountsPanel.eUse') }} <b>{{ tr('aiAccountsPanel.testar') }}</b>.</p>
    </section>

    <AiCliLoginDialog :provider="login.provider.value" :status="login.status.value" :busy="login.busy.value" :error="login.error.value" @close="login.close" @submit="login.submitCode" @retry="login.provider.value && login.start(login.provider.value)" />
    <ConfirmDialog :open="disconnecting !== null" :message="tr('aiAccounts.disconnectQuestion', { product: disconnecting ? providerInfo(disconnecting).cli?.product : '' })" detail="As contas em modo Assinatura deste provedor deixarão de funcionar até conectar novamente." @cancel="disconnecting = null" @confirm="async () => { const p = disconnecting; disconnecting = null; if (p) await login.logout(p) }" />

    <AiAccountModal :open="modalOpen" :account="editing" :saving="ai.saving.value" :error="ai.error.value" @close="modalOpen = false" @save="save" @delete="deleting = editing" />
    <ConfirmDialog :open="deleting !== null" :message="tr('aiAccountsPanel.excluirAContaQuotName', { name: deleting?.name })" detail="A chave de API cadastrada será apagada e não poderá ser recuperada." :busy="ai.saving.value" @cancel="deleting = null" @confirm="confirmDelete" />
  </div>
</template>

<style scoped>
.aip { display: flex; flex-direction: column; gap: 1rem; }
.aip-toolbar { display: flex; flex-wrap: wrap; align-items: center; justify-content: space-between; gap: 0.75rem; }
.aip-help { margin: 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.aip-erro { margin: 0; padding: 0.7rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.aip-ok { margin: 0; padding: 0.55rem 1rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-success); background: var(--c-success-bg); border-radius: var(--radius-md); }
.aip-empty { margin: 0; padding: 2rem 1rem; font-size: var(--fs-sm); text-align: center; color: var(--c-text-muted); background: var(--c-surface-2); border: 1px dashed var(--c-border-strong); border-radius: var(--radius-lg); }
.aip-group h4 { display: flex; align-items: center; gap: 0.5rem; margin: 0 0 0.5rem; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.aip-group h4 span { padding: 0 0.5rem; letter-spacing: 0; color: var(--c-text-muted); background: var(--c-surface-3); border-radius: var(--radius-pill); }
.aip-list { display: flex; flex-direction: column; gap: 0.6rem; margin: 0; padding: 0; list-style: none; }
.aip-card { --pc: #6e3f75; display: flex; align-items: center; gap: 0.9rem; padding: 0.8rem 1rem; background: var(--c-surface); border: 1px solid var(--c-border); border-left: 4px solid var(--pc); border-radius: var(--radius-md); box-shadow: var(--shadow-xs); transition: box-shadow var(--dur-2) var(--ease), transform var(--dur-2) var(--ease); }
.aip-card:hover { box-shadow: var(--shadow-md); transform: translateY(-1px); }
.aip-card.off { opacity: 0.65; }
.aip-logo { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.4rem; height: 2.4rem; font-weight: 800; color: #fff; background: var(--pc); border-radius: 10px; box-shadow: 0 6px 12px -6px var(--pc); }
.aip-main { flex: 1; min-width: 0; }
.aip-title { display: flex; flex-wrap: wrap; align-items: center; gap: 0.4rem; }
.aip-title b { color: var(--c-ink); }
.aip-tag { padding: 0.05rem 0.55rem; font-size: 0.68rem; font-weight: 800; border-radius: var(--radius-pill); }
.aip-tag--def { color: #fff; background: linear-gradient(135deg, #8a52a3, #6e3f75); }
.aip-tag--sub { color: #7a4d00; background: #f3dfb8; }
.aip-tag--on { color: var(--c-success); background: var(--c-success-bg); }
.aip-tag--off { color: var(--c-text-muted); background: var(--c-surface-3); }
.aip-meta { display: flex; flex-wrap: wrap; gap: 0.2rem 0.35rem; font-size: var(--fs-xs); color: var(--c-text-muted); }
.aip-url { max-width: 18rem; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.aip-key { font-family: var(--font-mono); }
.aip-test { margin: 0.35rem 0 0; font-size: var(--fs-xs); font-weight: 600; }
.aip-test small { margin-left: 0.4rem; font-weight: 400; opacity: 0.7; }
.aip-test.ok { color: var(--t-ok-fg); }
.aip-test.bad { color: var(--c-danger); }
.aip-actions { display: flex; flex: none; align-items: center; gap: 0.4rem; }
.aip-btn { padding: 0.35rem 0.9rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: var(--c-primary); cursor: pointer; background: var(--c-primary-50); border: 1px solid var(--c-primary-200); border-radius: var(--radius-pill); transition: all var(--dur-1) var(--ease); }
.aip-btn:hover:not(:disabled) { color: #fff; background: var(--c-primary); }
.aip-btn:disabled { opacity: 0.6; cursor: wait; }
.aip-icon { display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); }
.aip-icon:hover { color: var(--c-primary); border-color: var(--c-primary-200); background: var(--c-primary-50); }
.aip-icon--del { color: var(--c-danger-solid); border-color: var(--c-danger-border); }
.aip-icon--del:hover { color: var(--c-danger); background: var(--c-danger-bg); border-color: var(--c-danger); }
@media (max-width: 640px) { .aip-card { flex-wrap: wrap; } .aip-actions { width: 100%; justify-content: flex-end; } }
.aip-logo--sm { width: 1.9rem; height: 1.9rem; font-size: 0.8rem; border-radius: 8px; }
.aip-env { padding: 1rem 1.1rem; background: linear-gradient(160deg, var(--c-primary-50), var(--c-surface-2)); border: 1px solid var(--c-primary-200); border-radius: var(--radius-lg); }
.aip-env header { display: flex; align-items: center; justify-content: space-between; gap: 0.75rem; }
.aip-env h4 { margin: 0; font-size: var(--fs-sm); font-weight: 800; color: var(--c-primary); }
.aip-env > p { margin: 0.4rem 0 0.7rem; font-size: var(--fs-sm); color: var(--c-text-muted); }
.aip-env ul { display: flex; flex-direction: column; gap: 0.5rem; margin: 0; padding: 0; list-style: none; }
.aip-env li { display: flex; flex-wrap: wrap; align-items: center; gap: 0.7rem; padding: 0.55rem 0.7rem; background: var(--c-surface); border: 1px solid var(--c-border); border-radius: var(--radius-md); }
.aip-env-main { display: flex; flex: 1 1 12rem; flex-direction: column; min-width: 0; font-size: var(--fs-sm); }
.aip-env-main b { color: var(--c-ink); }
.aip-env-st { font-size: var(--fs-xs); color: var(--c-text-muted); }
.aip-env-st.ok { color: var(--t-ok-fg); }
.aip-env-st.bad { color: var(--c-danger); }
.aip-env-actions { display: flex; flex-wrap: wrap; align-items: center; gap: 0.5rem; }
.aip-conn { font-size: var(--fs-xs); font-weight: 700; color: var(--t-ok-fg); }
.aip-primary { padding: 0.4rem 1rem; font: inherit; font-size: var(--fs-xs); font-weight: 700; color: #fff; cursor: pointer; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); border: 0; border-radius: var(--radius-pill); box-shadow: 0 6px 12px -6px #6e3f75b0; }
.aip-primary:hover { filter: brightness(1.08); }
.aip-btn--danger { color: var(--c-danger-solid); background: none; border-color: var(--c-danger-border); }
.aip-btn--danger:hover:not(:disabled) { color: #fff; background: var(--c-danger-solid); }
.aip-env-note { margin: 0.6rem 0 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
.aip-env code { font-family: var(--font-mono); }
</style>
