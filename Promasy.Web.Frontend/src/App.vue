<template>
  <Toast/>
  <router-view v-if="isSessionReady"></router-view>
  <div v-else-if="isRestoreFailed" class="flex flex-col items-center justify-center gap-6 min-h-screen">
    <Message severity="error" :closable="false">{{ t("sessionNotRefreshed") }}</Message>
    <Button :label="t('tryAgain')" icon="pi pi-refresh" @click="restoreSessionAsync"></Button>
  </div>
</template>

<script lang="ts" setup>
import { setPrimeVueLocale } from "@/i18n";
import { usePrimeVue } from "primevue/config";
import { onMounted, ref } from "vue";
import Toast from "primevue/toast";
import { initStores } from "./store";
import { useSessionStore } from "./store/session";
import { isTokenExpired } from "./utils/token-utils";
import LocalStore, { keys } from "./services/local-store";
import { useI18n } from "vue-i18n";
import { useRouter } from "vue-router";

initStores();

const sessionStore = useSessionStore();
const { locale, t } = useI18n();
const primeVue = usePrimeVue();
const router = useRouter();
// pages read the permissions while rendering, so they wait until the stored session is restored
const isSessionReady = ref(false);
const isRestoreFailed = ref(false);

initLocale();
initDarkMode();
onMounted(restoreSessionAsync);

async function restoreSessionAsync() {
  isRestoreFailed.value = false;
  try {
    isSessionReady.value = await initUserAsync();
  } catch {
    // no answer from the server
  }
  isRestoreFailed.value = !isSessionReady.value;
}

function initDarkMode() {
  applyDarkMode(sessionStore.darkMode);
  sessionStore.$subscribe((mutation, state) => {
    applyDarkMode(state.darkMode);
  });
}

function applyDarkMode(isDark: boolean) {
  if (isDark) {
    document.documentElement.classList.add("app-dark");
  } else {
    document.documentElement.classList.remove("app-dark");
  }
}

function initLocale() {
  locale.value = sessionStore.locale;
  setPrimeVueLocale(primeVue, locale.value);
  sessionStore.$subscribe((mutation, state) => {
    if (state.locale !== locale.value) {
      locale.value = state.locale;
      setPrimeVueLocale(primeVue, locale.value);
    }
  });
}

/**
 * @returns false when the token could not be refreshed, but the session is not over
 */
async function initUserAsync(): Promise<boolean> {
  const token = LocalStore.get(keys.token);
  if (token) {
    sessionStore.loginWithToken(token);
    if (isTokenExpired(token)) {
      const isRefreshed = await sessionStore.refreshTokenAsync();
      if (!sessionStore.user) {
        await router.push({ name: "Login" });
      } else if (!isRefreshed) {
        return false;
      }
    } else {
      await sessionStore.loadPermissionsAsync();
    }
  }
  return true;
}
</script>