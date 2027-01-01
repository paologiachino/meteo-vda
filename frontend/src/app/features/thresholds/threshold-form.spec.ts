import { thresholds } from '../../core/fake-thresholds';
import { changeText, GROUPS, readEntry, shownUnit, shownValue } from './threshold-form';

const { fields } = thresholds();
const field = (name: string) => fields.find((f) => f.name === name)!;

describe('the groups', () => {
  it('have every threshold, once', () => {
    expect(GROUPS.map(({ title }) => title)).toEqual([
      'Caldo',
      'Neve',
      'Pioggia',
      'Foehn',
      'Distanza',
    ]);
    expect(GROUPS.flatMap(({ names }) => names).sort()).toEqual(
      fields.map(({ name }) => name).sort(),
    );
  });
});

describe('readEntry', () => {
  it.each([
    ['rain_1_hour', '15,5', 15.5],
    ['rain_1_hour', '15.5', 15.5],
    ['rain_1_hour', ' 16 ', 16],
    ['rain_coldest', '-2,5', -2.5],
    ['rain_coldest', '-5', -5],
    ['rain_coldest', '5', 5],
    ['heat_percentage', '95', 95],
    ['heat_days', '4', 4],
    ['heat_days', '4,0', 4],
    ['foehn_wind_speed', '18', 5],
    ['foehn_wind_speed', '7,2', 2],
    ['foehn_wind_speed', '72', 20],
  ])('%s "%s" is %d', (name, text, value) => {
    expect(readEntry(field(name), text)).toEqual({ value });
  });

  it.each([
    ['rain_1_hour', '', 'Serve un numero'],
    ['rain_1_hour', '  ', 'Serve un numero'],
    ['rain_1_hour', 'abc', 'Serve un numero'],
    ['rain_1_hour', '15 gradi', 'Serve un numero'],
    ['rain_1_hour', '1e1', 'Serve un numero'],
    ['rain_1_hour', '1,2,3', 'Serve un numero'],
    ['rain_coldest', '5,1', 'Da -5 a 5'],
    ['rain_coldest', '-6', 'Da -5 a 5'],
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
    ['rain_coldest', 1.5, '1,5', '°C'],
    ['heat_percentage', 90, '90', '%'],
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
    ['heat_percentage', 90, 95, 'Caldo, giorni superati: da 90 a 95 %'],
    ['heat_days', 3, 4, 'Caldo, giorni di fila: da 3 a 4'],
    ['foehn_wind_speed', 5, 6, 'Foehn, vento: da 18 a 21,6 km/h'],
    ['foehn_first_month', 11, 10, 'Foehn, primo mese: da novembre a ottobre'],
  ])('%s', (name, from, to, text) => {
    expect(
      changeText({ saved_at: '', name, from, to }, field(name)).replaceAll('\u00a0', ' '),
    ).toBe(text);
  });
});
