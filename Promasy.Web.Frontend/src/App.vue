<template>
  <Toast/>
  <router-view v-if="isSessionReady"></router-view>
  <div v-else-if="isRestoreFailed" class="flex flex-col items-center justify-center gap-6 min-h-screen">
    <Message severity="error" :closable="false">{{ t("sessionNotRefreshed") }}</Message>
    <div class="flex gap-4">
      <Button :label="t('tryAgain')" icon="pi pi-refresh" @click="restoreSessionAsync"></Button>
      <Button :label="t('signOut')" icon="pi pi-sign-out" severity="danger" @click="signOutAsync"></Button>
    </div>
  </div>
</template>

<script lang="ts" setup>
import { setPrimeVueLocale } from "@/i18n";
import { usePrimeVue } from "primevue/config";
import { onMounted, ref, watch } from "vue";
import Toast from "primevue/toast";
import { useToast } from "primevue/usetoast";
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
const toast = useToast();
// pages read the permissions while rendering, so they wait until the stored session is restored
const isSessionReady = ref(false);
const isRestoreFailed = ref(false);

initLocale();
initDarkMode();
onMounted(restoreSessionAsync);

watch(() => sessionStore.isRevokeFailed, (isRevokeFailed) => {
  if (isRevokeFailed) {
    // stays until closed, the user has to know about it
    toast.add({ severity: "warn", summary: t("sessionStillActive"), detail: t("sessionStillActiveDetails") });
  }
});

async function restoreSessionAsync() {
  isRestoreFailed.value = false;
  try {
    isSessionReady.value = await initUserAsync();
  } catch {
    // no answer from the server
  }
  isRestoreFailed.value = !isSessionReady.value;
}

async function signOutAsync() {
  isRestoreFailed.value = false;
  await router.push({ name: "Logout" });
  isSessionReady.value = true;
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
  if (!token && sessionStore.user) {
    // the user has signed out in another tab before the retry
    sessionStore.endSession();
    await router.push({ name: "Login" });
  }
  if (token) {
    try {
      sessionStore.loginWithToken(token);
    } catch {
      // the stored token is damaged or has an old format
      LocalStore.remove(keys.token);
      sessionStore.endSession();
      await router.push({ name: "Login" });
      return true;
    }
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