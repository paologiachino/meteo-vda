import { ChartHandle, ChartOption } from './chart-renderer';

/** Stands in for ChartRenderer in the tests: records what would be drawn. */
export class FakeChartRenderer {
  /** The options of each chart, the first and the later ones. */
  readonly charts: ChartOption[][] = [];
  /** Charts drawn and not disposed yet. */
  live = 0;

  async render(_element: HTMLElement, option: ChartOption): Promise<ChartHandle> {
    const options = [option];
    this.charts.push(options);
    this.live++;
    return { setOption: (next) => options.push(next), dispose: () => this.live-- };
  }
}
