<script setup lang="ts">
import { useI18n } from '../i18n'
import { computed, ref, watch } from 'vue'
import { SCM_PROVIDERS, scmProviderInfo, type ScmConnection, type ScmConnectionInput, type ScmProvider } from '@/domain/sourceControl/ScmConnection'
import ToggleSwitch from './ToggleSwitch.vue'
const { tr, tl } = useI18n()

const props = defineProps<{ open: boolean; connection: ScmConnection | null; saving?: boolean; error?: string }>()
const emit = defineEmits<{ close: []; save: [input: ScmConnectionInput]; delete: [] }>()

const provider = ref<ScmProvider>('GitHub')
const name = ref('')
const baseUrl = ref('')
const username = ref('')
const organization = ref('')
const token = ref('')
const showToken = ref(false)
const active = ref(true)

const info = computed(() => scmProviderInfo(provider.value))
const isEdit = computed(() => props.connection !== null)
const keepsToken = computed(() => !!props.connection && props.connection.provider === provider.value && props.connection.hasToken)

watch(() => props.open, (open) => {
  if (!open) return
  const c = props.connection
  provider.value = c?.provider ?? 'GitHub'
  name.value = c?.name ?? ''
  baseUrl.value = c?.baseUrl ?? ''
  username.value = c?.username ?? ''
  organization.value = c?.organization ?? ''
  token.value = ''
  showToken.value = false
  active.value = c?.active ?? true
}, { immediate: true })

function submit() {
  emit('save', { name: name.value, provider: provider.value, baseUrl: baseUrl.value, username: username.value, organization: organization.value, token: token.value, active: active.value })
}
</script>

<template>
  <Teleport to="body">
    <div v-if="open" class="scm-backdrop" data-test="scm-modal" @click.self="emit('close')">
      <form class="scm" novalidate @submit.prevent="submit">
        <header class="scm-hero">
          <span class="scm-orb" aria-hidden="true"><svg width="22" height="22" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><circle cx="6" cy="6" r="2.5" /><circle cx="6" cy="18" r="2.5" /><circle cx="18" cy="8" r="2.5" /><path d="M6 8.5v7" /><path d="M18 10.5c0 4-6 3-11 6" /></svg></span>
          <div>
            <h2>{{ isEdit ? tl('Editar conexão de repositório') : tl('Nova conexão de repositório') }}</h2>
            <p>{{ tr('scmConnectionModal.dadosDeAcessoAoServico') }}</p>
          </div>
          <button type="button" class="scm-x" :aria-label="tr('common.fechar')" data-test="scm-close" @click="emit('close')"><svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M18 6 6 18" /><path d="M6 6l12 12" /></svg></button>
        </header>

        <div class="scm-body">
          <fieldset class="scm-group">
            <legend>{{ tr('scmConnectionModal.servico') }}</legend>
            <div class="scm-tiles">
              <button v-for="p in SCM_PROVIDERS" :key="p.id" type="button" class="scm-tile" :class="{ on: provider === p.id }" :style="{ '--pc': p.color }" :data-test="`scm-provider-${p.id}`" :aria-pressed="provider === p.id" @click="provider = p.id">
                <i>{{ p.label[0] }}</i><span>{{ p.label }}</span>
              </button>
            </div>
          </fieldset>
          <p class="scm-desc">{{ info.description }}</p>

          <label class="scm-field"><span>{{ tr('scmConnectionModal.nomeDaConexao') }}</span><input v-model="name" data-test="scm-name" class="scm-input" type="text" :placeholder="`ex.: ${info.label} — empresa`" maxlength="100" /></label>

          <label class="scm-field">
            <span>{{ tr('scmConnectionModal.enderecoDoServidor') }} <em v-if="!info.needsUrl">{{ tr('common.opcional') }}</em></span>
            <input v-model="baseUrl" data-test="scm-url" class="scm-input" type="url" :placeholder="info.urlPlaceholder" />
          </label>

          <div class="scm-row">
            <label v-if="info.needsUsername" class="scm-field"><span>{{ tr('scmConnectionModal.usuario') }}</span><input v-model="username" data-test="scm-username" class="scm-input" type="text" autocomplete="off" maxlength="100" :placeholder="tr('scmConnectionModal.seuUsuario')" /></label>
            <label class="scm-field"><span>{{ info.organizationLabel }} <em v-if="!info.needsOrganization">{{ tr('common.opcional') }}</em></span><input v-model="organization" data-test="scm-org" class="scm-input" type="text" autocomplete="off" maxlength="100" :placeholder="info.organizationPlaceholder" /></label>
          </div>

          <label class="scm-field">
            <span>{{ info.tokenLabel }} <em v-if="keepsToken">{{ tr('scmConnectionModal.deixeEmBrancoParaManter', { tokenHint: connection?.tokenHint }) }}</em></span>
            <span class="scm-key">
              <input v-model="token" data-test="scm-token" class="scm-input" :type="showToken ? 'text' : 'password'" autocomplete="new-password" spellcheck="false" :placeholder="keepsToken ? '••••••••••••' : tl('cole o token aqui')" />
              <button type="button" class="scm-eye" :aria-label="showToken ? tl('Ocultar token') : tl('Mostrar token')" @click="showToken = !showToken">
                <svg width="16" height="16" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round" stroke-linejoin="round"><path d="M2 12s3.5-7 10-7 10 7 10 7-3.5 7-10 7S2 12 2 12z" /><circle cx="12" cy="12" r="3" /><path v-if="!showToken" d="M4 4l16 16" /></svg>
              </button>
            </span>
            <small class="scm-note">{{ tr('scmConnectionModal.oTokenEGuardadoCifrado') }}</small>
          </label>
          <p class="scm-tip" data-test="scm-token-help">{{ info.tokenHelp }}</p>

          <div class="scm-toggles"><ToggleSwitch v-model="active" :label="tr('scmConnectionModal.conexaoAtiva')" /></div>
          <p v-if="error" class="scm-erro" role="alert" data-test="scm-error">{{ error }}</p>
        </div>

        <footer class="scm-foot">
          <button v-if="isEdit" type="button" class="scm-del" data-test="scm-delete" @click="emit('delete')">{{ tr('scmConnectionModal.excluirConexao') }}</button>
          <span class="scm-grow" />
          <button type="button" class="app-btn app-btn--outline" @click="emit('close')">{{ tr('common.cancelar') }}</button>
          <button type="submit" class="app-btn scm-save" data-test="scm-save" :disabled="saving">{{ saving ? tl('Salvando...') : tl('Salvar') }}</button>
        </footer>
      </form>
    </div>
  </Teleport>
</template>

<style scoped>
.scm-backdrop { position: fixed; inset: 0; z-index: 84; display: flex; align-items: center; justify-content: center; padding: 1rem; background: radial-gradient(80% 80% at 50% 0%, #43234a99, #151515cc); backdrop-filter: blur(5px); }
.scm { display: flex; flex-direction: column; width: min(42rem, 100%); max-height: calc(100vh - 2rem); overflow: hidden; background: var(--c-surface); border: 1px solid #ffffff2e; border-radius: var(--radius-lg); box-shadow: 0 30px 80px -20px #000000a0; }
.scm-hero { position: relative; display: flex; align-items: center; gap: 0.9rem; padding: 1.1rem 1.4rem; color: #fff; background: radial-gradient(120% 160% at 0% 0%, #8a52a3 0%, transparent 60%), linear-gradient(135deg, #5a2f66, #2b1531); }
.scm-orb { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 2.6rem; height: 2.6rem; color: #f3dfb8; background: #ffffff1f; border: 1px solid #ffffff40; border-radius: 50%; box-shadow: 0 0 24px #d6b98c66; }
.scm-hero h2 { margin: 0; font-size: 1.1rem; font-weight: 800; }
.scm-hero p { margin: 0; font-size: var(--fs-xs); opacity: 0.8; }
.scm-x { position: absolute; top: 0.8rem; right: 0.8rem; display: inline-flex; align-items: center; justify-content: center; width: 1.9rem; height: 1.9rem; color: #fff; cursor: pointer; background: #ffffff26; border: 0; border-radius: 50%; }
.scm-x:hover { background: #ffffff4d; }
.scm-body { display: flex; flex-direction: column; gap: 0.9rem; padding: 1.1rem 1.4rem; overflow-y: auto; }
.scm-group { margin: 0; padding: 0; border: 0; }
.scm-group legend { padding: 0; margin-bottom: 0.4rem; font-size: var(--fs-xs); font-weight: 800; letter-spacing: 0.08em; text-transform: uppercase; color: var(--c-primary); }
.scm-tiles { display: grid; grid-template-columns: repeat(auto-fill, minmax(9.5rem, 1fr)); gap: 0.45rem; }
.scm-tile { --pc: #6e3f75; display: flex; align-items: center; gap: 0.55rem; padding: 0.5rem 0.65rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; text-align: left; color: var(--c-text); cursor: pointer; background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-md); transition: all var(--dur-1) var(--ease); }
.scm-tile i { display: inline-flex; flex: none; align-items: center; justify-content: center; width: 1.7rem; height: 1.7rem; font-size: 0.8rem; font-style: normal; font-weight: 800; color: #fff; background: var(--pc); border-radius: 8px; }
.scm-tile span { min-width: 0; overflow: hidden; text-overflow: ellipsis; white-space: nowrap; }
.scm-tile:hover { border-color: var(--pc); transform: translateY(-1px); }
.scm-tile.on { border-color: var(--pc); background: color-mix(in srgb, var(--pc) 9%, var(--c-surface)); box-shadow: 0 0 0 2px color-mix(in srgb, var(--pc) 35%, transparent); }
.scm-desc { margin: -0.2rem 0 0; font-size: var(--fs-sm); color: var(--c-text-muted); }
.scm-field { display: flex; flex-direction: column; gap: 0.3rem; min-width: 0; font-size: var(--fs-xs); font-weight: 700; color: var(--c-text-muted); }
.scm-field em { font-style: normal; font-weight: 500; color: var(--c-text-faint); }
.scm-input { width: 100%; box-sizing: border-box; padding: 0.55rem 0.75rem; font: inherit; font-size: var(--fs-sm); font-weight: 400; color: var(--c-text); background: var(--c-surface); border: 1px solid var(--c-border-strong); border-radius: var(--radius-sm); }
.scm-input:focus { border-color: var(--c-primary); box-shadow: var(--ring); outline: none; }
.scm-key { position: relative; display: block; }
.scm-key .scm-input { padding-right: 2.6rem; font-family: var(--font-mono); }
.scm-eye { position: absolute; top: 50%; right: 0.35rem; display: inline-flex; align-items: center; justify-content: center; width: 2rem; height: 2rem; color: var(--c-text-muted); cursor: pointer; background: none; border: 0; border-radius: var(--radius-sm); transform: translateY(-50%); }
.scm-eye:hover { color: var(--c-primary); background: var(--c-primary-50); }
.scm-note { font-weight: 400; color: var(--c-text-faint); }
.scm-row { display: flex; flex-wrap: wrap; gap: 0.7rem; }
.scm-row .scm-field { flex: 1 1 12rem; }
.scm-grow { flex: 1; }
.scm-tip { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-xs); color: var(--c-text-muted); background: var(--c-primary-50); border: 1px dashed var(--c-primary-200); border-radius: var(--radius-md); }
.scm-toggles { display: flex; flex-wrap: wrap; gap: 0.6rem 1.5rem; }
.scm-erro { margin: 0; padding: 0.55rem 0.8rem; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger); background: var(--c-danger-bg); border: 1px solid var(--c-danger-border); border-radius: var(--radius-md); }
.scm-foot { display: flex; align-items: center; gap: 0.75rem; padding: 0.8rem 1.4rem; border-top: 1px solid var(--c-border); background: var(--c-surface-2); }
.scm-del { padding: 0.4rem 0.9rem; font: inherit; font-size: var(--fs-sm); font-weight: 600; color: var(--c-danger-solid); cursor: pointer; background: none; border: 1px solid var(--c-danger-border); border-radius: var(--radius-pill); }
.scm-del:hover { color: var(--c-danger); background: var(--c-danger-bg); }
.scm-save { color: #fff; background: linear-gradient(135deg, #8a52a3, var(--c-primary)); box-shadow: 0 8px 16px -8px #6e3f75b0; }
@media (max-width: 640px) { .scm-backdrop { padding: 0; } .scm { width: 100%; height: 100%; max-height: 100%; border-radius: 0; } }
</style>
