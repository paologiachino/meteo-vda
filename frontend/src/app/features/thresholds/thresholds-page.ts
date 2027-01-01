import { NgTemplateOutlet } from '@angular/common';
import { HttpErrorResponse } from '@angular/common/http';
import { Component, computed, DestroyRef, DOCUMENT, inject, signal } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { RouterLink } from '@angular/router';

import { MeteoApi } from '../../core/meteo-api';
import { EventType, Thresholds, ThresholdsSaved } from '../../core/meteo-api.types';
import { formatWhen } from '../../shared/format';
import {
  aloneLabel,
  changeText,
  GROUPS,
  HEAT_BANDS,
  heatName,
  isMonth,
  MONTHS,
  readEntry,
  shownUnit,
  shownValue,
  thresholdLabel,
} from './threshold-form';

const EVENTS: readonly { type: EventType; label: string }[] = [
  { type: 'snowfall', label: 'Nevicate' },
  { type: 'intense_rain', label: 'Piogge intense' },
  { type: 'prolonged_rain', label: 'Piogge prolungate' },
  { type: 'heat', label: 'Periodi di caldo' },
  { type: 'foehn', label: 'Foehn' },
];

/** From when on something is an event: corrected by hand, and the events are found again. */
@Component({
  selector: 'app-thresholds-page',
  imports: [NgTemplateOutlet, RouterLink],
  templateUrl: './thresholds-page.html',
  host: { '(window:beforeunload)': 'beforeClosing($event)' },
})
export class ThresholdsPage {
  private readonly api = inject(MeteoApi);
  private readonly window = inject(DOCUMENT).defaultView;
  private readonly destroyRef = inject(DestroyRef);

  protected readonly groups = GROUPS;
  protected readonly bands = HEAT_BANDS;
  protected readonly months = MONTHS;
  protected readonly heatName = heatName;
  protected readonly isMonth = isMonth;
  /** The month of the heat shown on a phone. */
  protected readonly month = signal(new Date().getMonth() + 1);

  protected readonly saved = signal<Thresholds | null>(null);
  protected readonly failed = signal(false);
  protected readonly saving = signal(false);
  /** Why it was not saved. */
  protected readonly refusal = signal<{ text: string; reload: boolean } | null>(null);
  protected readonly outcome = signal<readonly string[] | null>(null);
  /** What was written, by name; the others are as saved. */
  private readonly written = signal<Readonly<Record<string, string>>>({});

  protected readonly entries = computed(
    () =>
      new Map(
        (this.saved()?.fields ?? []).map((field) => {
          const text = this.written()[field.name] ?? shownValue(field, field.value);
          const entry = readEntry(field, text);
          return [
            field.name,
            {
              name: field.name,
              label: thresholdLabel(field.name),
              text,
              unit: shownUnit(field),
              // The decimal keyboard of the iPhone has no minus
              keyboard: field.min < 0 ? 'text' : field.whole ? 'numeric' : 'decimal',
              value: 'value' in entry ? entry.value : null,
              problem: 'problem' in entry ? entry.problem : null,
              changed: !('value' in entry) || entry.value !== field.value,
            },
          ];
        }),
      ),
  );
  protected readonly wrong = computed(() =>
    [...this.entries().values()].filter((e) => e.problem !== null).map((e) => aloneLabel(e.name)),
  );
  protected readonly changed = computed(() => [...this.entries().values()].some((e) => e.changed));
  protected readonly canSave = computed(
    () => this.changed() && this.wrong().length === 0 && !this.saving(),
  );
  protected readonly changes = computed(() => {
    const saved = this.saved();
    const now = new Date();
    return (saved?.changes ?? []).flatMap((change) => {
      const field = saved!.fields.find(({ name }) => name === change.name);
      return field
        ? [{ when: formatWhen(change.saved_at, now), text: changeText(change, field) }]
        : [];
    });
  });

  constructor() {
    this.load();
  }

  /** Asked by the route. */
  canLeave(): boolean {
    return (
      !this.changed() ||
      (this.window?.confirm('Le modifiche alle soglie non sono salvate. Uscire lo stesso?') ?? true)
    );
  }

  protected beforeClosing(event: Event): void {
    if (this.changed()) {
      event.preventDefault();
    }
  }

  protected load(): void {
    this.failed.set(false);
    this.api
      .thresholds()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (thresholds) => {
          this.saved.set(thresholds);
          this.refusal.set(null);
        },
        error: () => this.failed.set(true),
      });
  }

  /** What was changed here stays, over what was saved meanwhile. */
  protected reload(): void {
    const entries = this.entries();
    this.written.set(
      Object.fromEntries(
        Object.entries(this.written()).filter(([name]) => entries.get(name)?.changed),
      ),
    );
    this.load();
  }

  protected write(name: string, { target }: Event): void {
    const { value } = target as HTMLInputElement | HTMLSelectElement;
    this.written.set({ ...this.written(), [name]: value });
    this.outcome.set(null);
  }

  protected chooseMonth({ target }: Event): void {
    this.month.set(Number((target as HTMLSelectElement).value));
  }

  protected fillInitial(): void {
    const { fields } = this.saved()!;
    this.written.set(Object.fromEntries(fields.map((f) => [f.name, shownValue(f, f.initial)])));
    this.outcome.set(null);
  }

  protected save(): void {
    const before = this.saved();
    if (!this.canSave() || !before) {
      return;
    }
    const values = Object.fromEntries([...this.entries()].map(([name, e]) => [name, e.value!]));
    this.saving.set(true);
    this.refusal.set(null);
    this.outcome.set(null);
    this.api
      .saveThresholds(before.id, values)
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (answer) => this.showSaved(before, values, answer),
        error: (error: unknown) => {
          this.saving.set(false);
          this.refusal.set(refusalOf(error instanceof HttpErrorResponse ? error.status : 0));
        },
      });
  }

  private showSaved(
    before: Thresholds,
    values: Record<string, number>,
    { id, before: had, after: has }: ThresholdsSaved,
  ): void {
    this.saved.set({
      ...before,
      id,
      fields: before.fields.map((field) => ({ ...field, value: values[field.name] })),
    });
    this.written.set({});
    this.outcome.set(EVENTS.map(({ type, label }) => `${label}: da ${had[type]} a ${has[type]}`));
    // For the list of the changes; without it, what was saved is already here
    this.api
      .thresholds()
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe({
        next: (thresholds) => {
          this.saved.set(thresholds);
          this.saving.set(false);
        },
        error: () => this.saving.set(false),
      });
  }
}

function refusalOf(status: number): { text: string; reload: boolean } {
  switch (status) {
    case 409:
      return { text: "Le soglie sono state cambiate da un'altra pagina.", reload: true };
    case 503:
      return { text: 'Un calcolo è in corso, riprova tra poco.', reload: false };
    case 400:
    case 429:
    case 500:
      return { text: 'Non è stato salvato nulla: il servizio non ci è riuscito.', reload: false };
    default:
      // Of a proxy, or of nobody: the service may have gone on
      return {
        text: 'Non è arrivata una risposta: ricarica per vedere se le soglie sono state salvate.',
        reload: true,
      };
  }
}
