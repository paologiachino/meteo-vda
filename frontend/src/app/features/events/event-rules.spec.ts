import { thresholds } from '../../core/fake-thresholds';
import { eventRules } from './event-rules';

const rules = (changes: Record<string, number> = {}) =>
  eventRules(
    thresholds().fields.map((field) => ({ ...field, value: changes[field.name] ?? field.value })),
  ).map((rule) => rule.replaceAll('\u00a0', ' '));

describe('eventRules', () => {
  it('has the thresholds in use', () => {
    expect(rules()).toEqual([
      'Nevicata: in 24 ore almeno 10 cm in più, in almeno 3 stazioni entro 20 km. Il salto improvviso di un sensore non conta.',
      "Pioggia intensa: almeno 15 mm in un'ora o 30 mm in 3 ore. Prolungata: almeno 50 mm in 24 ore o 80 mm in 72. Basta una stazione.",
      'Caldo anomalo: per almeno 3 giorni di fila, in almeno 3 stazioni, la massima supera quella del 90% degli stessi giorni, 15 prima e 15 dopo, negli altri anni in archivio.',
      "Foehn, da novembre a marzo: in 3 ore l'umidità cala di almeno 30 punti e scende sotto il 45%, la temperatura sale di almeno 3 °C e il vento arriva a 18 km/h. Almeno 3 stazioni in almeno 2 zone, entro 500 m di quota, lo devono vedere nelle stesse ore.",
    ]);
  });

  it('follows them when they change', () => {
    const [snow, , , foehn] = rules({
      snow_24_hours: 12.5,
      foehn_stations_together: 5,
      foehn_zones_together: 1,
      foehn_first_month: 10,
      foehn_last_month: 10,
      foehn_wind_speed: 6,
    });
    expect(snow).toContain('almeno 12,5 cm in più');
    expect(foehn).toContain('Foehn, a ottobre:');
    expect(foehn).toContain('21,6 km/h');
    expect(foehn).toContain('Almeno 5 stazioni, entro 500 m di quota');
  });
});
