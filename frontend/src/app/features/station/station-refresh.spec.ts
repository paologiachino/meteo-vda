import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { ComponentFixture, TestBed } from '@angular/core/testing';

import { StationRefresh } from './station-refresh';

describe('StationRefresh', () => {
  let fixture: ComponentFixture<StationRefresh>;
  let http: HttpTestingController;
  let updated: number;

  beforeEach(async () => {
    vi.useFakeTimers({ now: new Date('2026-12-25T08:00:00Z'), toFake: ['Date'] });
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    http = TestBed.inject(HttpTestingController);
    fixture = TestBed.createComponent(StationRefresh);
    fixture.componentRef.setInput('station', 7);
    updated = 0;
    fixture.componentInstance.updated.subscribe(() => updated++);
    await fixture.whenStable();
  });
  afterEach(() => {
    http.verify();
    vi.useRealTimers();
  });

  const press = () => fixture.nativeElement.querySelector('button').click();
  const asked = () => http.expectOne('/api/v1/stations/7/read');
  const status = async () => {
    await fixture.whenStable();
    return fixture.nativeElement.querySelector('[role=status]').textContent;
  };

  it('asks nothing until it is pressed, and once for two presses', async () => {
    http.expectNone(() => true);
    press();
    press();
    asked().flush({ read: true, read_at: '2026-12-25T08:00:00Z' });
    expect(await status()).toBe('Aggiornata.');
    expect(updated).toBe(1);
  });

  it('says when it was already read', async () => {
    press();
    asked().flush({ read: false, read_at: '2026-12-25T07:16:00Z' });
    expect(await status()).toContain('Già aggiornata: oggi 8:16.');
    expect(updated).toBe(1);
  });

  it.each([
    [429, 'Troppi aggiornamenti'],
    [503, 'La Regione ora non risponde'],
    [502, 'Non aggiornata'],
  ])('explains a %d and can be pressed again', async (code, text) => {
    press();
    asked().flush(null, { status: code, statusText: 'No' });
    expect(await status()).toContain(text);
    expect(updated).toBe(0);
    press();
    asked();
  });

  it('says nothing of a station that was left', async () => {
    press();
    const first = asked();
    fixture.componentRef.setInput('station', 8);
    await fixture.whenStable();
    first.flush(null, { status: 503, statusText: 'No' });
    expect(await status()).toBe('');
  });
});
