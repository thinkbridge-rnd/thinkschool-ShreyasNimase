import { ComponentFixture, TestBed } from '@angular/core/testing';

import { TOAST_MS, Toast } from './toast';

describe('Toast', () => {
  let fixture: ComponentFixture<Toast>;
  let dismissed: number;

  function show(message: string): void {
    fixture.componentRef.setInput('message', message);
    fixture.detectChanges();
  }

  function setup(message: string): HTMLElement {
    vi.useFakeTimers({ toFake: ['setTimeout', 'clearTimeout', 'Date'] });
    fixture = TestBed.createComponent(Toast);
    dismissed = 0;
    fixture.componentInstance.dismissed.subscribe(() => dismissed++);
    show(message);
    return fixture.nativeElement as HTMLElement;
  }

  function wait(ms: number): void {
    vi.advanceTimersByTime(ms);
    fixture.detectChanges();
  }

  function fire(el: HTMLElement, type: string): void {
    el.querySelector('.toast')?.dispatchEvent(new Event(type));
    fixture.detectChanges();
  }

  afterEach(() => vi.useRealTimers());

  it('render_noticeTone_usesNeutralStyleNotTheSuccessOne', () => {
    const el = setup('');
    fixture.componentRef.setInput('tone', 'notice');
    show('Log in required to add a quote.');

    const toast = el.querySelector('.toast') as HTMLElement;
    expect(toast.classList).toContain('toast--notice');
    expect(toast.classList).toContain('toast--shown');
  });

  it('render_defaultTone_isSuccessWithoutNoticeClass', () => {
    const el = setup('Quote added successfully');

    expect(el.querySelector('.toast')?.classList).not.toContain('toast--notice');
  });

  it('render_emptyMessage_keepsOnlyAnEmptyStatusAndNeverDismisses', () => {
    const el = setup('');

    wait(TOAST_MS * 2);

    expect(el.querySelector('[role="status"]')?.textContent?.trim()).toBe('');
    expect(el.querySelector('button')).toBeNull();
    expect(el.querySelector('.toast--shown')).toBeNull();
    expect(dismissed).toBe(0);
  });

  it('render_message_showsItWithANamedCloseButton', () => {
    const el = setup('Quote added successfully');

    expect(el.querySelector('[role="status"]')?.textContent?.trim()).toBe(
      'Quote added successfully',
    );
    const button = el.querySelector('button');
    expect(button?.getAttribute('aria-label')).toBe('Dismiss notification');
    expect(button?.querySelector('[aria-hidden="true"]')?.textContent).toBe('×');
  });

  it('timer_fiveSecondsPass_dismissesOnce', () => {
    setup('Saved');

    wait(TOAST_MS - 1);
    const before = dismissed;
    wait(1);

    expect(before).toBe(0);
    expect(dismissed).toBe(1);
  });

  it.each([
    ['mouseenter', 'mouseleave'],
    ['focusin', 'focusout'],
  ])('timer_%sThen%s_pausesAndResumesWithTheTimeLeft', (pause, resume) => {
    const el = setup('Saved');
    wait(3000);

    fire(el, pause);
    wait(TOAST_MS * 2);
    const whilePaused = dismissed;
    fire(el, resume);
    wait(1999);
    const justBefore = dismissed;
    wait(1);

    expect(whilePaused).toBe(0);
    expect(justBefore).toBe(0);
    expect(dismissed).toBe(1);
  });

  it('close_clicked_dismissesAndTheNextMessageGetsAFullTimer', () => {
    const el = setup('Saved');
    fire(el, 'mouseenter');

    el.querySelector('button')?.click();
    show('');
    const afterClick = dismissed;
    show('Saved');
    wait(TOAST_MS);

    expect(afterClick).toBe(1);
    expect(dismissed).toBe(2);
  });
});
