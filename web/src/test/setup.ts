import '@testing-library/jest-dom';
import i18n from '../i18n';

// Most tests assert the Spanish UI; tests about language switching change it themselves.
beforeEach(async () => {
  await i18n.changeLanguage('es');
});
