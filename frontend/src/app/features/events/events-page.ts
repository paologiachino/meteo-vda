import {
  Component,
  computed,
  DestroyRef,
  effect,
  inject,
  input,
  signal,
  untracked,
} from '@angular/core';
import { Router, RouterLink } from '@angular/router';
import { Subscription } from 'rxjs';

import { MeteoApi } from '../../core/meteo-api';
import { EventsAnswer, NaturalEvent } from '../../core/meteo-api.types';
import { StationsStore } from '../../core/stations.store';
import { Choice } from '../../shared/choice';
import { formatDay, formatWhen, since } from '../../shared/format';
import { Sign } from '../../shared/sign';
import { StationsStatus } from '../../shared/stations-status';
import { eventAddress } from './event-address';
import {
  EVENT_KINDS,
  EVENT_PERIODS,
  EVENT_SEASONS,
  EventKind,
  EventPeriod,
  eventRange,
  EventSeason,
  eventSign,
  isOfKind,
  isOfSeason,
  readEventPeriod,
  readKind,
  readSeason,
} from './event-filter';
import { eventRules } from './event-rules';
import { eventSummary, eventTitle, eventWhen } from './event-text';

/** The natural events the service found in the measurements: those going on, then the others. */
@Component({
  selector: 'app-events-page',
  imports: [Choice, RouterLink, Sign, StationsStatus],
  templateUrl: './events-page.html',
})
export class EventsPage {
  /** From the address. */
  readonly tipo = input<string>();
  readonly periodo = input<string>();
  readonly stagione = input<string>();

  protected readonly store = inject(StationsStore);
  private readonly api = inject(MeteoApi);
  private readonly router = inject(Router);
  private asking?: Subscription;
  private askingRules?: Subscription;

  protected readonly kinds = EVENT_KINDS;
  protected readonly periods = EVENT_PERIODS;
  protected readonly seasons = EVENT_SEASONS;
  protected readonly kind = computed(() => readKind(this.tipo()));
  protected readonly season = computed(() => readSeason(this.stagione()));
  /** A shorter one could have nothing of the season. */
  protected readonly period = computed(() =>
    this.season() === 'all' ? readEventPeriod(this.periodo()) : '1y',
  );

  /** Kept while another period is asked. */
  protected readonly answer = signal<EventsAnswer | null>(null);
  protected readonly loading = signal(false);
  protected readonly failed = signal(false);
  /** Null until the thresholds come: the events do not need them. */
  protected readonly rules = signal<readonly string[] | null>(null);

  protected readonly groups = computed(() => {
    const events = (this.answer()?.events ?? []).filter(
      (event) => isOfKind(event, this.kind()) && isOfSeason(event, this.season()),
    );
    return [
      { title: 'In corso', events: events.filter((e) => e.ongoing).map((e) => this.shown(e)) },
      { title: 'Passati', events: events.filter((e) => !e.ongoing).map((e) => this.shown(e)) },
    ].filter((group) => group.events.length > 0);
  });
  /** Why there is nothing to see. */
  protected readonly nothing = computed(() => {
    const answer = this.answer();
    // What came before can be of a shorter period
    if (!answer || this.loading() || this.failed() || this.groups().length > 0) {
      return null;
    }
    if (answer.calculated_at === null) {
      return 'Gli eventi non sono ancora stati cercati.';
    }
    return answer.measured_since === null
      ? 'Non ci sono ancora misure in archivio.'
      : `Nessun evento in questo periodo. Le misure partono ${since(formatDay(new Date(answer.measured_since), this.store.now()))}.`;
  });
  protected readonly calculated = computed(() => {
    const at = this.answer()?.calculated_at;
    return at ? formatWhen(at, this.store.now()) : null;
  });

  constructor() {
    this.store.load();
    inject(DestroyRef).onDestroy(() => {
      this.asking?.unsubscribe();
      this.askingRules?.unsubscribe();
    });
    // Also when the stations are asked again, as in a page left open
    effect(() => {
      const [period, now] = [this.period(), this.store.now()];
      untracked(() => this.load(period, now));
    });
  }

  protected retry(): void {
    this.load(this.period(), new Date());
  }

  protected chooseKind(kind: EventKind): void {
    this.choose(kind, this.period(), this.season());
  }

  protected choosePeriod(period: EventPeriod): void {
    this.choose(this.kind(), period, period === '1y' ? this.season() : 'all');
  }

  protected chooseSeason(season: EventSeason): void {
    this.choose(this.kind(), season === 'all' ? this.period() : '1y', season);
  }

  private choose(kind: EventKind, period: EventPeriod, season: EventSeason): void {
    void this.router.navigate([], {
      queryParams: {
        tipo: EVENT_KINDS.find((k) => k.value === kind)?.address || null,
        periodo: EVENT_PERIODS.find((p) => p.value === period)?.address || null,
        stagione: EVENT_SEASONS.find((s) => s.value === season)?.address || null,
      },
      // "Back" leaves the page, not the last choice; and the page stays where it is
      replaceUrl: true,
      scroll: 'manual',
    });
  }

  private load(period: EventPeriod, now: Date): void {
    // Only the last question counts
    this.asking?.unsubscribe();
    this.loading.set(true);
    this.failed.set(false);
    const { from, to } = eventRange(period, now);
    this.asking = this.api.events(from, to).subscribe({
      next: (answer) => {
        this.answer.set(answer);
        this.loading.set(false);
      },
      error: () => {
        this.failed.set(true);
        this.loading.set(false);
      },
    });
    // On its own: the events, which can come first, would end it
    this.askingRules?.unsubscribe();
    this.askingRules = this.api.thresholds().subscribe({
      next: ({ fields }) => this.rules.set(eventRules(fields)),
      // The link to them is there all the same
      error: () => this.rules.set(null),
    });
  }

  private shown(event: NaturalEvent) {
    return {
      // They have no number: two of a type that begin together are of other stations, or bands
      key: [
        event.type,
        event.start,
        event.elevation_band,
        event.stations[0].id,
        event.stations[0].start,
      ].join(' '),
      address: eventAddress(event),
      sign: eventSign(event.type),
      title: eventTitle(event),
      when: eventWhen(event, this.store.now()),
      summary: eventSummary(event),
    };
  }
}
