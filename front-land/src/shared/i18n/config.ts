import i18n from 'i18next';
import { initReactI18next } from 'react-i18next';
import LanguageDetector from 'i18next-browser-languagedetector';

import srCommon from '../../locales/sr/common.json';
import srProfile from '../../locales/sr/profile.json';
import srApartments from '../../locales/sr/apartments.json';
import srAuth from '../../locales/sr/auth.json';
import srRoommates from '../../locales/sr/roommates.json';
import srChat from '../../locales/sr/chat.json';
import srDashboard from '../../locales/sr/dashboard.json';
import srSupport from '../../locales/sr/support.json';
import srPricing from '../../locales/sr/pricing.json';
import srFooter from '../../locales/sr/footer.json';
import srRoommateAnalytics from '../../locales/sr/roommateAnalytics.json';
import srAnalytics from '../../locales/sr/analytics.json';
import srPremium from '../../locales/sr/premium.json';
import srMessages from '../../locales/sr/messages.json';
import srSavedSearches from '../../locales/sr/savedSearches.json';
import srSearchRequests from '../../locales/sr/searchRequests.json';
import srMachineLearning from '../../locales/sr/machineLearning.json';
import srNotifications from '../../locales/sr/notifications.json';
import srAppointments from '../../locales/sr/appointments.json';
import srPayments from '../../locales/sr/payments.json';
import srSubscriptions from '../../locales/sr/subscriptions.json';
import srApplications from '../../locales/sr/applications.json';
import srValidation from '../../locales/sr/validation.json';
import srPairing from '../../locales/sr/pairing.json';
import srBills from '../../locales/sr/bills.json';
import srReviews from '../../locales/sr/reviews.json';

import enCommon from '../../locales/en/common.json';
import enProfile from '../../locales/en/profile.json';
import enApartments from '../../locales/en/apartments.json';
import enAuth from '../../locales/en/auth.json';
import enRoommates from '../../locales/en/roommates.json';
import enChat from '../../locales/en/chat.json';
import enDashboard from '../../locales/en/dashboard.json';
import enSupport from '../../locales/en/support.json';
import enPricing from '../../locales/en/pricing.json';
import enFooter from '../../locales/en/footer.json';
import enRoommateAnalytics from '../../locales/en/roommateAnalytics.json';
import enAnalytics from '../../locales/en/analytics.json';
import enPremium from '../../locales/en/premium.json';
import enMessages from '../../locales/en/messages.json';
import enSavedSearches from '../../locales/en/savedSearches.json';
import enSearchRequests from '../../locales/en/searchRequests.json';
import enMachineLearning from '../../locales/en/machineLearning.json';
import enNotifications from '../../locales/en/notifications.json';
import enAppointments from '../../locales/en/appointments.json';
import enPayments from '../../locales/en/payments.json';
import enSubscriptions from '../../locales/en/subscriptions.json';
import enApplications from '../../locales/en/applications.json';
import enValidation from '../../locales/en/validation.json';
import enPairing from '../../locales/en/pairing.json';
import enBills from '../../locales/en/bills.json';
import enReviews from '../../locales/en/reviews.json';

import ruCommon from '../../locales/ru/common.json';
import ruProfile from '../../locales/ru/profile.json';
import ruApartments from '../../locales/ru/apartments.json';
import ruAuth from '../../locales/ru/auth.json';
import ruRoommates from '../../locales/ru/roommates.json';
import ruChat from '../../locales/ru/chat.json';
import ruDashboard from '../../locales/ru/dashboard.json';
import ruSupport from '../../locales/ru/support.json';
import ruPricing from '../../locales/ru/pricing.json';
import ruFooter from '../../locales/ru/footer.json';
import ruRoommateAnalytics from '../../locales/ru/roommateAnalytics.json';
import ruAnalytics from '../../locales/ru/analytics.json';
import ruPremium from '../../locales/ru/premium.json';
import ruMessages from '../../locales/ru/messages.json';
import ruSavedSearches from '../../locales/ru/savedSearches.json';
import ruSearchRequests from '../../locales/ru/searchRequests.json';
import ruMachineLearning from '../../locales/ru/machineLearning.json';
import ruNotifications from '../../locales/ru/notifications.json';
import ruAppointments from '../../locales/ru/appointments.json';
import ruPayments from '../../locales/ru/payments.json';
import ruSubscriptions from '../../locales/ru/subscriptions.json';
import ruApplications from '../../locales/ru/applications.json';
import ruValidation from '../../locales/ru/validation.json';
import ruPairing from '../../locales/ru/pairing.json';
import ruBills from '../../locales/ru/bills.json';
import ruReviews from '../../locales/ru/reviews.json';

import deCommon from '../../locales/de/common.json';
import deProfile from '../../locales/de/profile.json';
import deApartments from '../../locales/de/apartments.json';
import deAuth from '../../locales/de/auth.json';
import deRoommates from '../../locales/de/roommates.json';
import deChat from '../../locales/de/chat.json';
import deDashboard from '../../locales/de/dashboard.json';
import deSupport from '../../locales/de/support.json';
import dePricing from '../../locales/de/pricing.json';
import deFooter from '../../locales/de/footer.json';
import deRoommateAnalytics from '../../locales/de/roommateAnalytics.json';
import deAnalytics from '../../locales/de/analytics.json';
import dePremium from '../../locales/de/premium.json';
import deMessages from '../../locales/de/messages.json';
import deSavedSearches from '../../locales/de/savedSearches.json';
import deSearchRequests from '../../locales/de/searchRequests.json';
import deMachineLearning from '../../locales/de/machineLearning.json';
import deNotifications from '../../locales/de/notifications.json';
import deAppointments from '../../locales/de/appointments.json';
import dePayments from '../../locales/de/payments.json';
import deSubscriptions from '../../locales/de/subscriptions.json';
import deApplications from '../../locales/de/applications.json';
import deValidation from '../../locales/de/validation.json';
import dePairing from '../../locales/de/pairing.json';
import deBills from '../../locales/de/bills.json';
import deReviews from '../../locales/de/reviews.json';

i18n
  .use(LanguageDetector)
  .use(initReactI18next)
  .init({
    resources: {
      sr: {
        common: srCommon,
        profile: srProfile,
        apartments: srApartments,
        auth: srAuth,
        roommates: srRoommates,
        chat: srChat,
        dashboard: srDashboard,
        support: srSupport,
        pricing: srPricing,
        footer: srFooter,
        roommateAnalytics: srRoommateAnalytics,
        analytics: srAnalytics,
        premium: srPremium,
        messages: srMessages,
        savedSearches: srSavedSearches,
        searchRequests: srSearchRequests,
        machineLearning: srMachineLearning,
        notifications: srNotifications,
        appointments: srAppointments,
        payments: srPayments,
        subscriptions: srSubscriptions,
        applications: srApplications,
        validation: srValidation,
        pairing: srPairing,
        bills: srBills,
        reviews: srReviews,
      },
      en: {
        common: enCommon,
        profile: enProfile,
        apartments: enApartments,
        auth: enAuth,
        roommates: enRoommates,
        chat: enChat,
        dashboard: enDashboard,
        support: enSupport,
        pricing: enPricing,
        footer: enFooter,
        roommateAnalytics: enRoommateAnalytics,
        analytics: enAnalytics,
        premium: enPremium,
        messages: enMessages,
        savedSearches: enSavedSearches,
        searchRequests: enSearchRequests,
        machineLearning: enMachineLearning,
        notifications: enNotifications,
        appointments: enAppointments,
        payments: enPayments,
        subscriptions: enSubscriptions,
        applications: enApplications,
        validation: enValidation,
        pairing: enPairing,
        bills: enBills,
        reviews: enReviews,
      },
      ru: {
        common: ruCommon,
        profile: ruProfile,
        apartments: ruApartments,
        auth: ruAuth,
        roommates: ruRoommates,
        chat: ruChat,
        dashboard: ruDashboard,
        support: ruSupport,
        pricing: ruPricing,
        footer: ruFooter,
        roommateAnalytics: ruRoommateAnalytics,
        analytics: ruAnalytics,
        premium: ruPremium,
        messages: ruMessages,
        savedSearches: ruSavedSearches,
        searchRequests: ruSearchRequests,
        machineLearning: ruMachineLearning,
        notifications: ruNotifications,
        appointments: ruAppointments,
        payments: ruPayments,
        subscriptions: ruSubscriptions,
        applications: ruApplications,
        validation: ruValidation,
        pairing: ruPairing,
        bills: ruBills,
        reviews: ruReviews,
      },
      de: {
        common: deCommon,
        profile: deProfile,
        apartments: deApartments,
        auth: deAuth,
        roommates: deRoommates,
        chat: deChat,
        dashboard: deDashboard,
        support: deSupport,
        pricing: dePricing,
        footer: deFooter,
        roommateAnalytics: deRoommateAnalytics,
        analytics: deAnalytics,
        premium: dePremium,
        messages: deMessages,
        savedSearches: deSavedSearches,
        searchRequests: deSearchRequests,
        machineLearning: deMachineLearning,
        notifications: deNotifications,
        appointments: deAppointments,
        payments: dePayments,
        subscriptions: deSubscriptions,
        applications: deApplications,
        validation: deValidation,
        pairing: dePairing,
        bills: deBills,
        reviews: deReviews,
      },
    },
    fallbackLng: 'sr',
    defaultNS: 'common',
    ns: ['common', 'profile', 'apartments', 'auth', 'roommates', 'chat', 'dashboard', 'support', 'pricing', 'footer', 'roommateAnalytics', 'analytics', 'premium', 'messages', 'savedSearches', 'searchRequests', 'machineLearning', 'notifications', 'appointments', 'payments', 'subscriptions', 'applications', 'validation', 'pairing', 'bills', 'reviews'],
    interpolation: {
      escapeValue: false,
    },
    detection: {
      order: ['localStorage', 'navigator'],
      caches: ['localStorage'],
    },
  });

export default i18n;

