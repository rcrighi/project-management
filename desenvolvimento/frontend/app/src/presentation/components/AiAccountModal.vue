<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import { AI_PROVIDERS, providerInfo, type AiAccount, type AiAccountInput, type AiAuthMode, type AiProvider } from '@/domain/ai/AiAccount'
import ToggleSwitch from './ToggleSwitch.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; account: AiAccount | null; saving?: boolean; error?: string }>()
const emit = defineEmits<{ close: []; save: [input: AiAccountInput]; delete: [] }>()

const provider = ref<AiProvider>('OpenAI')
const name = ref('')
const model = ref('')
const baseUrl = ref('')
const apiKey = ref('')
const showKey = ref(false)
const authMode = ref<AiAuthMode>('ApiKey')
const active = ref(true)
const isDefault = ref(false)

const info = computed(() => providerInfo(provider.value))
const subscription = computed(() => authMode.value === 'Subscription' && !!info.value.cli)
const isEdit = computed(() => props.account !== null)
const keepsKey = computed(() => !!props.account && props.account.provider === provider.value && props.account.hasApiKey && authMode.value === 'ApiKey')
const cloud = AI_PROVIDERS.filter((p) => !p.local)
const local = AI_PROVIDERS.filter((p) => p.local)

watch(() => props.open, (open) => {
  if (!open) return
  const a = props.account
  provider.value = a?.provider ?? 'OpenAI'
  name.value = a?.name ?? ''
  authMode.value = a?.authMode ?? 'ApiKey'
  model.value = a?.model ?? ''
  baseUrl.value = a?.baseUrl ?? ''
  apiKey.value = ''
  showKey.value = false
  active.value = a?.active ?? true
  isDefault.value = a?.isDefault ?? false
}, { immediate: true })

watch(provider, (p) => { if (!providerInfo(p).cli) authMode.value = 'ApiKey' })
watch(active, (v) => { if (!v) isDefault.value = false })

function submit() {
  emit('save', { name: name.value, provider: provider.value, model: model.value, baseUrl: baseUrl.value, apiKey: apiKey.value, active: active.value, isDefault: isDefault.value, authMode: subscription.value ? 'Subscription' : 'ApiKey' })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="aim-backdrop" data-test="ai-modal" @click.self="emit('close')">
      <form class="aim" novalidate @submit.prevent="submit">
        <header class="aim-hero">
          <span class="aim-orb" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M12 3l1.9 5.1L19 10l-5.1 1.9L12 17l-1.9-5.1L5 10l5.1-1.9z" /><path d="M19 15l.8 2.2L22 18l-2.2.8L19 21l-.8-2.2L16 18l2.2-.8z" /></svg></span>
          <div>
            <h2>{{ isEdit ? tl('Editar conta de IA') : tl('Nova conta de IA') }}</h2>
            <p>{{ tr('aiAccountModal.conecteUmProvedorNaNuvem') }}</p>
          </div>
          <button type="button" class="aim-x" :aria-label="tr('common.fechar')" data-test="ai-close" @click="emit('close')"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg></button>
        </header>

        <div class="aim-body">
          <fieldset class="aim-group">
            <legend>{{ tr('aiAccountModal.naNuvem') }}</legend>
            <div class="aim-tiles">
              <button v-for="p in cloud" :key="p.id" type="button" class="aim-tile" :class="{ on: provider === p.id }" :style="{ '--pc': p.color }" :data-test="`ai-provider-${p.id}`" :aria-pressed="provider === p.id" @click="provider = p.id">
                <i>{{ p.label[0] }}</i><span>{{ p.label }}</span>
              </button>
            </div>
          </fieldset>
          <fieldset class="aim-group">
            <legend>{{ tr('aiAccountModal.iaLocal') }} <small>{{ tr('aiAccountModal.rodaNoSeuServidor') }}</small></legend>
            <div class="aim-tiles">
              <button v-for="p in local" :key="p.id" type="button" class="aim-tile" :class="{ on: provider === p.id }" :style="{ '--pc': p.color }" :data-test="`ai-provider-${p.id}`" :aria-pressed="provider === p.id" @click="provider = p.id">
                <i>{{ p.label[0] }}</i><span>{{ p.label }}</span>
              </button>
            </div>
          </fieldset>
          <p class="aim-desc">{{ info.description }}</p>

          <div v-if="info.cli" class="aim-auth" role="radiogroup" :aria-label="tr('aiAccountModal.formaDeAutenticacao')">
            <button type="button" role="radio" :aria-checked="authMode === 'ApiKey'" class="aim-auth-btn" :class="{ on: authMode === 'ApiKey' }" data-test="auth-apikey" @click="authMode = 'ApiKey'">
              <b>{{ tr('aiAccountModal.chaveDeApi') }}</b><small>{{ tr('aiAccountModal.cobrancaPorUsoDiretoNa') }}</small>
            </button>
            <button type="button" role="radio" :aria-checked="authMode === 'Subscription'" class="aim-auth-btn" :class="{ on: authMode === 'Subscription' }" data-test="auth-subscription" @click="authMode = 'Subscription'">
              <b>{{ tr('aiAccountModal.assinaturaCli') }}</b><small>{{ tr('aiAccountModal.productSemChaveDeApi', { product: info.cli.product }) }}</small>
            </button>
          </div>

          <label class="aim-field"><span>{{ tr('aiAccountModal.nomeDaConta') }}</span><input v-model="name" data-test="ai-name" class="aim-input" type="text" :placeholder="tr('aiAccountModal.exLabelProducao', { label: info.label })" maxlength="100" /></label>

          <div v-if="subscription && info.cli" class="aim-sub" data-test="subscription-help">
            <p>{{ tr('aiAccountModal.oKronyxUsaraOCli') }} <code>{{ info.cli.command }}</code>{{ tr('aiAccountModal.executadoNoServidorDaApi') }} <b>{{ tr('aiAccountModal.suaAssinatura') }}</b> {{ tr('aiAccountModal.nenhumaChaveDeApiOu') }}</p>
            <ol><li v-for="step in info.cli.setup" :key="step">{{ step }}</li><li>{{ tr('aiAccountModal.useOBotao') }} <b>{{ tr('aiAccountModal.testar') }}</b> {{ tr('aiAccountModal.daContaParaConfirmar') }}</li></ol>
            <p class="aim-sub-note">{{ tr('aiAccountModal.oCliRodaDentroDo') }}</p>
          </div>

          <label v-if="!subscription && (info.needsKey || !info.local)" class="aim-field">
            <span>{{ tr('aiAccountModal.chaveDeApi') }} <em v-if="keepsKey">{{ tr('aiAccountModal.deixeEmBrancoParaManter', { apiKeyHint: account?.apiKeyHint }) }}</em></span>
            <span class="aim-key">
              <input v-model="apiKey" data-test="ai-key" class="aim-input" :type="showKey ? 'text' : 'password'" autocomplete="new-password" spellcheck="false" :placeholder="keepsKey ? '••••••••••••' : tl('cole a chave aqui')" />
              <button type="button" class="aim-eye" :aria-label="showKey ? tl('Ocultar chave') : tl('Mostrar chave')" @click="showKey = !showKey">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" /><circle cx="12" cy="12" r="3" /><path v-if="!showKey" d="M4 4l16 16" /></svg>
              </button>
            </span>
            <small class="aim-note">{{ tr('aiAccountModal.aChaveEGuardadaCifrada') }}</small>
          </label>
          <label v-else-if="!subscription" class="aim-field">
            <span>{{ tr('aiAccountModal.chaveDeApi') }} <em>{{ tr('common.opcional') }}</em></span>
            <input v-model="apiKey" data-test="ai-key" class="aim-input" type="password" autocomplete="new-password" :placeholder="keepsKey ? '••••••••••••' : tl('só se o servidor exigir')" />
          </label>

          <div class="aim-row">
            <label class="aim-field"><span>{{ tr('aiAccountModal.modeloPadrao') }} <em>{{ tr('common.opcional') }}</em></span><input v-model="model" data-test="ai-model" class="aim-input" type="text" :placeholder="info.modelPlaceholder" maxlength="100" /></label>
            <label v-if="!subscription" class="aim-field aim-grow"><span>{{ info.local ? tl('Endereço do servidor') : info.needsUrl ? 'Endpoint' : tl('Endpoint personalizado') }} <em v-if="!info.needsUrl">{{ tr('common.opcional') }}</em></span><input v-model="baseUrl" data-test="ai-url" class="aim-input" type="url" :placeholder="info.urlPlaceholder" /></label>
          </div>
          <p v-if="info.local && !subscription" class="aim-tip">{{ tr('aiAccountModal.seAApiDoKronyx') }} <b>{{ tr('aiAccountModal.localhost') }}</b> {{ tr('aiAccountModal.apontaParaOConteinerPara') }} <b>http://host.docker.internal:{{ provider === 'LmStudio' ? '1234' : provider === 'Ollama' ? '11434' : tr('aiAccountModal.port') }}</b>.</p>

          <div class="aim-toggles">
            <ToggleSwitch v-model="active" :label="tr('aiAccountModal.contaAtiva')" />
            <ToggleSwitch v-model="isDefault" :label="tr('aiAccountModal.usarComoContaPadrao')" :disabled="!active" />
          </div>
          <p v-if="error" class="aim-erro" role="alert" data-test="ai-error">{{ error }}</p>
        </div>

        <footer class="aim-foot">
          <button v-if="isEdit" type="button" class="aim-del" data-test="ai-delete" @click="emit('delete')">{{ tr('aiAccountModal.excluirConta') }}</button>
          <span class="aim-grow" />
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn aim-save" data-test="ai-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.aim-backdrop { position: fixed; inset: 0; z-index: 84; display: flex; align-items: center; justify-content: center; padding: 1rem; background: radial-gradient(80% 80% at 50% 0%, #43234a99, #151515cc); backdrop-filter: blur(5px); }
.aim { display: flex; flex-direction: column; width: min(42rem, 100%); max-height: calc(100vh - 2rem); overflow: hidden; background: var(--c-surface); border: 1px solid #ffffff2e; border-radius: var(--radius-lg); box-shadow: 0 30px 80px -20px #000000a0; }
.aim-hero { position: relative; display: flex; align-items: center; gap: 0.9rem; padding: 1.1rem 1.4rem; color: #fff; background: radial-gradient(120% 160% at 0% 0%, #8a52a3 0%, transparent 60%), linear-gradient(135deg, #5a2f66, #2b1531); }
.aim-orb { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.6rem; height: 2.6rem; color: #f3dfb8; background: #ffffff1f; border: 1px solid #ffffff40; border-radius: 50%; box-shadow: 0 0 24px #d6b98c66; }
.aim-hero h2 { margin: 0; font-size: 1.1rem; font-weight: 800; }
.aim-hero p { margin: 0; font-size: var(--fs-xs); opacity: 0.8; }
.aim-x { position: absolute; top: 0.8rem; right: 0.8rem; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background: #ffffff26; border: 0; border-radius: 50%; }
.aim-x:hover { background: #ffffff4d; }
.aim-body { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.1rem 1.4rem; overflow-y: auto; }
.aim-group { margin: 0; padding: 0; border: 0; }
.aim-group legend { padding: 0; margin-bottom: 0.4rem; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.aim-group legend small { margin-left: 0.4rem; font-weight: 500; letter-spacing: 0; text-transform: none; color: var(--c-text-faint); }
.aim-tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr)); gap: 0.45rem; }
.aim-tile { --pc: #6e3f75; display: flex; align-items: center; gap: 0.55rem; padding: 0.5rem 0.65rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); transition: all var(--dur-1) var(--ease); }
.aim-tile i { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.7rem; height: 1.7rem; font-size: 0.8rem; font-style: normal; font-weight: 800; color: #fff; background: var(--pc); border-radius: 8px; }
.aim-tile span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.aim-tile:hover { border-color: var(--pc); transform: translateY(-1px); }
.aim-tile.on { border-color: var(--pc); background: color-mix(in srgb, var(--pc) 9%, var(--c-surface)); box-shadow: 0 0 0 2px color-mix(in srgb, var(--pc) 35%, transparent); }
.aim-desc { margin: -0.2rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.aim-field { display: flex; flex-direction: column; gap: 0.3rem; min-width: 0; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.aim-field em { font-style: normal; font-weight: 500; color: var(--c-text-faint); }
.aim-input { width: 100%; box-sizing: border-box; padding: 0.55rem 0.75rem; font: inherit; font-size: var(--fs-sm); font-weight: 400; color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.aim-input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.aim-key { position: relative; display: block; }
.aim-key .aim-input { padding-right: 2.6rem; font-family: var(--font-mono); }
.aim-eye { position: absolute; top: 50%; right: 0.35rem; display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: var(--radius-sm); transform: translateY(-50%); }
.aim-eye:hover { color: var(--c-primary); background: var(--c-primary-50); }
.aim-note { font-weight: 400; color: var(--c-text-faint); }
.aim-row { display: flex; flex-wrap: wrap; gap: 0.7rem; }
.aim-row .aim-field { flex: 1 1 12rem; }
.aim-grow { flex: 1; }
.aim-tip { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-xs); color: var(--c-text-muted); background: var(--c-primary-50); border: 1px dashed var(--c-primary-200); border-radius: var(--radius-md); }
.aim-toggles { display: flex; flex-wrap: wrap; gap: 0.6rem 1.5rem; }
.aim-erro { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.aim-foot { display: flex; align-items: center; gap: 0.75rem; padding: 0.8rem 1.4rem; border-top: 1px solid var(--c-border); background: var(--c-surface-2); }
.aim-del { padding: 0.4rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger-solid); cursor: pointer; background: none; border: 1px solid var(--c-danger-border); border-radius: var(--radius-pill); }
.aim-del:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.aim-save { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 8px 16px -8px #6e3f75b0; }
@media (max-width: 640px) { .aim-backdrop { padding: 0; } .aim { width: 100%; height: 100%; max-height: 100%; border-radius: 0; } }
.aim-auth { display: grid; grid-template-columns: 1fr 1fr; gap: 0.5rem; }
.aim-auth-btn { display: flex; flex-direction: column; gap: 0.1rem; padding: 0.6rem 0.8rem; font: inherit; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); transition: all var(--dur-1) var(--ease); }
.aim-auth-btn b { font-size: var(--fs-sm); }
.aim-auth-btn small { font-size: var(--fs-xs); color: var(--c-text-muted); }
.aim-auth-btn:hover { border-color: var(--c-primary); }
.aim-auth-btn.on { background: var(--c-primary-50); border-color: var(--c-primary); box-shadow: var(--ring); }
.aim-sub { padding: 0.8rem 1rem; font-size: var(--fs-sm); color: var(--c-text); background: linear-gradient(160deg, var(--c-primary-50), #d6b98c1f); border: 1px solid var(--c-primary-200); border-radius: var(--radius-md); }
.aim-sub p { margin: 0 0 0.4rem; }
.aim-sub ol { margin: 0 0 0.4rem; padding-left: 1.2rem; }
.aim-sub code { padding: 0.05rem 0.4rem; font-family: var(--font-mono); background: var(--c-surface); border-radius: 4px; }
.aim-sub-note { margin: 0; font-size: var(--fs-xs); color: var(--c-text-muted); }
@media (max-width: 480px) { .aim-auth { grid-template-columns: 1fr; } }
</style>
