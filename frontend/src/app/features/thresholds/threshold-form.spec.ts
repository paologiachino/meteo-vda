import { thresholds } from '../../core/fake-thresholds';
import { changeText, GROUPS, readEntry, shownUnit, shownValue } from './threshold-form';

const { fields } = thresholds();
const field = (name: string) => fields.find((f) => f.name === name)!;

describe('the groups', () => {
  it('have every threshold but those of the heat by month, once', () => {
    expect(GROUPS.map(({ title }) => title)).toEqual([
      'Caldo',
      'Neve',
      'Pioggia',
      'Foehn',
      'Distanza',
    ]);
    expect(GROUPS.flatMap(({ names }) => names).sort()).toEqual(
      fields
        .map(({ name }) => name)
        .filter((name) => !/^heat_(low|middle|high)_/.test(name))
        .sort(),
    );
  });
});

describe('readEntry', () => {
  it.each([
    ['heat_low_1', '15,5', 15.5],
    ['heat_low_1', '15.5', 15.5],
    ['heat_low_1', ' 16 ', 16],
    ['heat_low_1', '-2,5', -2.5],
    ['heat_low_1', '-20', -20],
    ['heat_low_1', '45', 45],
    ['heat_days', '4', 4],
    ['heat_days', '4,0', 4],
    ['foehn_wind_speed', '18', 5],
    ['foehn_wind_speed', '7,2', 2],
    ['foehn_wind_speed', '72', 20],
  ])('%s "%s" is %d', (name, text, value) => {
    expect(readEntry(field(name), text)).toEqual({ value });
  });

  it.each([
    ['heat_low_1', '', 'Serve un numero'],
    ['heat_low_1', '  ', 'Serve un numero'],
    ['heat_low_1', 'abc', 'Serve un numero'],
    ['heat_low_1', '15 gradi', 'Serve un numero'],
    ['heat_low_1', '1e1', 'Serve un numero'],
    ['heat_low_1', '1,2,3', 'Serve un numero'],
    ['heat_low_1', '45,1', 'Da -20 a 45'],
    ['heat_low_1', '-21', 'Da -20 a 45'],
    ['heat_days', '', 'Serve un numero intero'],
    ['heat_days', '2,5', 'Serve un numero intero'],
    ['heat_days', '11', 'Da 2 a 10'],
    ['foehn_wind_speed', '7', 'Da 7,2 a 72'],
  ])('%s "%s": %s', (name, text, problem) => {
    expect(readEntry(field(name), text)).toEqual({ problem });
  });

  it('does not change what was not touched', () => {
    for (const value of [5, 5.1, 7.77, 4.987654321]) {
      const wind = { ...field('foehn_wind_speed'), value };
      expect(readEntry(wind, shownValue(wind, value))).toEqual({ value });
    }
  });

  it('shows again what was written in km/h', () => {
    for (let kmh = 8; kmh <= 72; kmh++) {
      const entry = readEntry(field('foehn_wind_speed'), String(kmh));
      expect('value' in entry && shownValue(field('foehn_wind_speed'), entry.value)).toBe(
        String(kmh),
      );
    }
  });
});

describe('what is shown', () => {
  it.each([
    ['heat_low_1', 15.5, '15,5', '°C'],
    ['rain_72_hours', 800, '800', 'mm'],
    ['foehn_wind_speed', 5, '18', 'km/h'],
    ['foehn_humidity_lost', 30, '30', 'punti'],
    ['foehn_humidity_below', 45, '45', '%'],
    ['heat_days', 3, '3', ''],
  ])('%s %d is "%s" %s', (name, value, text, unit) => {
    expect([shownValue(field(name), value), shownUnit(field(name))]).toEqual([text, unit]);
  });
});

describe('changeText', () => {
  it.each([
    ['snow_24_hours', 10, 12, 'Neve in 24 ore: da 10 a 12 cm'],
    ['heat_low_1', 15, 16.5, 'Caldo a gennaio, sotto 1000 m: da 15 a 16,5 °C'],
    ['heat_middle_8', 27, 26, 'Caldo ad agosto, tra 1000 e 2000 m: da 27 a 26 °C'],
    ['heat_high_12', 6, 7, 'Caldo a dicembre, sopra 2000 m: da 6 a 7 °C'],
    ['heat_days', 3, 4, 'Caldo, giorni di fila: da 3 a 4'],
    ['foehn_wind_speed', 5, 6, 'Foehn, vento: da 18 a 21,6 km/h'],
    ['foehn_first_month', 11, 10, 'Foehn, primo mese: da novembre a ottobre'],
  ])('%s', (name, from, to, text) => {
    expect(
      changeText({ saved_at: '', name, from, to }, field(name)).replaceAll('\u00a0', ' '),
    ).toBe(text);
  });
});
