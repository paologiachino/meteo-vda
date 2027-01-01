import { Injectable } from '@angular/core';
// Types only: they vanish from the bundle, ECharts itself is loaded on demand
import type { EChartsCoreOption } from 'echarts/core';

export type ChartOption = EChartsCoreOption;

/** A chart drawn in an element: what the components need of ECharts. */
export interface ChartHandle {
  setOption(option: ChartOption): void;
  dispose(): void;
}

/** Draws ECharts charts. Behind a service, so that the tests need no canvas. */
@Injectable({ providedIn: 'root' })
export class ChartRenderer {
  /** Charts of the same group move their pointers and tooltips together, matched by x value. */
  async render(element: HTMLElement, option: ChartOption, group: string): Promise<ChartHandle> {
    const echarts = await import('./echarts-setup');
    const chart = echarts.init(element, undefined, { renderer: 'canvas' });
    chart.setOption(option);
    chart.group = group;
    echarts.connect(group);
    // The chart draws at the element's size: follow it when the page reflows
    const observer = new ResizeObserver(() => chart.resize());
    observer.observe(element);
    return {
      // notMerge: the option is always whole, nothing of the previous one stays
      setOption: (next) => chart.setOption(next, { notMerge: true }),
      dispose: () => {
        observer.disconnect();
        chart.dispose();
      },
    };
  }
}
