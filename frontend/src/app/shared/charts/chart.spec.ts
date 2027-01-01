import { TestBed } from '@angular/core/testing';

import { Chart } from './chart';
import { ChartOption, ChartRenderer } from './chart-renderer';
import { FakeChartRenderer } from './fake-chart-renderer';

describe('Chart', () => {
  function create(renderer: Pick<ChartRenderer, 'render'>) {
    TestBed.configureTestingModule({ providers: [{ provide: ChartRenderer, useValue: renderer }] });
    const fixture = TestBed.createComponent(Chart);
    fixture.componentRef.setInput('option', { a: 1 });
    fixture.componentRef.setInput('label', 'Neve');
    fixture.componentRef.setInput('group', 'g');
    return fixture;
  }

  it('draws the option, redraws a new one and goes with the page', async () => {
    const fake = new FakeChartRenderer();
    const fixture = create(fake);
    await fixture.whenStable();
    fixture.componentRef.setInput('option', { a: 2 });
    await fixture.whenStable();
    expect(fake.charts).toEqual([[{ a: 1 }, { a: 2 }]]);
    expect(fixture.nativeElement.querySelector('[role=img]').getAttribute('aria-label')).toBe(
      'Neve',
    );
    fixture.destroy();
    expect(fake.live).toBe(0);
  });

  it('draws what changed while it was loading, and nothing after the page was left', async () => {
    const fake = new FakeChartRenderer();
    const waiting: (() => void)[] = [];
    const slow = {
      render: async (element: HTMLElement, option: ChartOption) => {
        await new Promise<void>((resolve) => waiting.push(resolve));
        return fake.render(element, option);
      },
    };
    const fixture = create(slow);
    await fixture.whenStable();
    fixture.componentRef.setInput('option', { a: 2 });
    await fixture.whenStable();
    waiting[0]();
    await vi.waitFor(() => expect(fake.charts).toEqual([[{ a: 1 }, { a: 2 }]]));

    const left = TestBed.createComponent(Chart);
    left.componentRef.setInput('option', {});
    left.componentRef.setInput('label', '');
    left.componentRef.setInput('group', 'g');
    await left.whenStable();
    left.destroy();
    waiting[1]();
    await vi.waitFor(() => expect(fake.charts).toHaveLength(2));
    await vi.waitFor(() => expect(fake.live).toBe(1));
  });

  it('says that it cannot be drawn', async () => {
    vi.spyOn(console, 'error').mockImplementation(() => undefined);
    const fixture = create({ render: () => Promise.reject(new Error('offline')) });
    await fixture.whenStable();
    expect(fixture.nativeElement.textContent).toContain('Non è stato possibile');
  });
});
