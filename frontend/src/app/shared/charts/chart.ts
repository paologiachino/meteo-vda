import {
  afterNextRender,
  Component,
  DestroyRef,
  effect,
  ElementRef,
  inject,
  input,
  signal,
  viewChild,
} from '@angular/core';

import { ChartHandle, ChartOption, ChartRenderer } from './chart-renderer';

/**
 * One ECharts chart. The pages build the option (plain data, easy to test) and
 * this draws it, redraws it when it changes and disposes it with the component.
 */
@Component({
  selector: 'app-chart',
  template: `
    @if (failed()) {
      <p class="text-sm text-muted">Non è stato possibile disegnare il grafico.</p>
    }
    <!-- Clipped: a tooltip, also hidden, stays where it was when the chart becomes narrower, and would
         make the page wider than the window -->
    <div
      #chart
      class="h-44 w-full overflow-clip"
      [class.hidden]="failed()"
      role="img"
      [attr.aria-label]="label()"
    ></div>
  `,
})
export class Chart {
  readonly option = input.required<ChartOption>();
  /** What the chart shows, for screen readers: a canvas says nothing. */
  readonly label = input.required<string>();
  /** Charts of the same group move their pointers and tooltips together. */
  readonly group = input.required<string>();

  private readonly element = viewChild.required<ElementRef<HTMLElement>>('chart');
  private readonly renderer = inject(ChartRenderer);
  protected readonly failed = signal(false);
  private readonly handle = signal<ChartHandle | null>(null);
  private drawn?: ChartOption;

  constructor() {
    let destroyed = false;
    inject(DestroyRef).onDestroy(() => {
      destroyed = true;
      this.handle()?.dispose();
    });
    // After the first render: the chart needs its element in the page, with a size
    afterNextRender(async () => {
      const option = this.option();
      let handle: ChartHandle;
      try {
        handle = await this.renderer.render(this.element().nativeElement, option, this.group());
      } catch (error) {
        // Offline, or a deploy removed the chunk of ECharts
        console.error('The chart could not be drawn', error);
        this.failed.set(true);
        return;
      }
      if (destroyed) {
        handle.dispose();
        return;
      }
      this.drawn = option;
      this.handle.set(handle);
    });
    // Also what changed while ECharts was loading
    effect(() => {
      const option = this.option();
      const handle = this.handle();
      if (handle && option !== this.drawn) {
        this.drawn = option;
        handle.setOption(option);
      }
    });
  }
}
