## Assumptions

- Pitch type defaults to **Tent**, so it is always one of the three options and needs no "required" error.
- Nights and dogs must be whole numbers. Empty nights or dogs is invalid, and dogs defaults to 0.
- "Not in the past" means before today's local date, so today is allowed. The date is compared as a `yyyy-MM-dd` string from `<input type="date">`.
- The spec doesn't say what submitting does, so the component emits a typed `booked` output containing the form values and the price estimate.
- The estimate shows "—" until nights and dogs are valid. It is in GBP and uses the rates exactly as given (the dog charge is per dog per night).
- Whitespace-only names are not rejected, since the spec only says required and max 80.

### src/app/campsite-booking/campsite-booking.component.ts

```ts
import { ChangeDetectionStrategy, Component, computed, DestroyRef, inject, output } from '@angular/core';
import { takeUntilDestroyed, toSignal } from '@angular/core/rxjs-interop';
import { AbstractControl, NonNullableFormBuilder, ReactiveFormsModule, ValidationErrors, ValidatorFn, Validators } from '@angular/forms';
import { CurrencyPipe } from '@angular/common';
import { map, startWith } from 'rxjs';

export type PitchType = 'Tent' | 'Caravan' | 'Motorhome';

export interface BookingRequest {
  guestName: string;
  email: string;
  arrivalDate: string;
  nights: number;
  pitchType: PitchType;
  electricHookUp: boolean;
  dogs: number;
  estimate: number;
}

export const PITCH_TYPES: readonly PitchType[] = ['Tent', 'Caravan', 'Motorhome'];

export const NIGHTS_MIN = 1;
export const NIGHTS_MAX = 14;
export const DOGS_MIN = 0;
export const DOGS_MAX = 2;

const PITCH_RATE: Record<PitchType, number> = { Tent: 32, Caravan: 40, Motorhome: 40 };
const ELECTRIC_RATE = 5;
const DOG_RATE = 2.5;

/** Formats a Date as yyyy-MM-dd using local time. */
export function toIsoDate(date: Date): string {
  const y = date.getFullYear();
  const m = String(date.getMonth() + 1).padStart(2, '0');
  const d = String(date.getDate()).padStart(2, '0');
  return `${y}-${m}-${d}`;
}

export function notInPastValidator(now: () => Date = () => new Date()): ValidatorFn {
  return (control: AbstractControl): ValidationErrors | null => {
    const value = control.value as string | null;
    if (!value) {
      return null; // handled by required
    }
    return value < toIsoDate(now()) ? { pastDate: true } : null;
  };
}

export function integerValidator(control: AbstractControl): ValidationErrors | null {
  const value: unknown = control.value;
  if (value === null || value === undefined || value === '') {
    return null;
  }
  return Number.isInteger(value) ? null : { integer: true };
}

function isIntInRange(value: number | null, min: number, max: number): value is number {
  return value !== null && Number.isInteger(value) && value >= min && value <= max;
}

export function calculateEstimate(
  pitchType: PitchType,
  electricHookUp: boolean,
  nights: number | null,
  dogs: number | null,
): number | null {
  if (!isIntInRange(nights, NIGHTS_MIN, NIGHTS_MAX) || !isIntInRange(dogs, DOGS_MIN, DOGS_MAX)) {
    return null;
  }
  const electric = electricHookUp && pitchType !== 'Tent' ? ELECTRIC_RATE : 0;
  const perNight = PITCH_RATE[pitchType] + electric + dogs * DOG_RATE;
  return perNight * nights;
}

@Component({
  selector: 'app-campsite-booking-form',
  imports: [ReactiveFormsModule, CurrencyPipe],
  templateUrl: './campsite-booking.component.html',
  changeDetection: ChangeDetectionStrategy.OnPush,
})
export class CampsiteBookingComponent {
  private readonly fb = inject(NonNullableFormBuilder);
  private readonly destroyRef = inject(DestroyRef);

  readonly booked = output<BookingRequest>();

  protected readonly pitchTypes = PITCH_TYPES;
  protected readonly minDate = toIsoDate(new Date());

  readonly form = this.fb.group({
    guestName: this.fb.control('', [Validators.required, Validators.maxLength(80)]),
    email: this.fb.control('', [Validators.required, Validators.email]),
    arrivalDate: this.fb.control('', [Validators.required, notInPastValidator()]),
    nights: this.fb.control<number | null>(null, [
      Validators.required,
      Validators.min(NIGHTS_MIN),
      Validators.max(NIGHTS_MAX),
      integerValidator,
    ]),
    pitchType: this.fb.control<PitchType>('Tent', [Validators.required]),
    electricHookUp: this.fb.control(false),
    dogs: this.fb.control<number | null>(0, [
      Validators.required,
      Validators.min(DOGS_MIN),
      Validators.max(DOGS_MAX),
      integerValidator,
    ]),
  });

  protected readonly c = this.form.controls;

  private readonly value = toSignal(
    this.form.valueChanges.pipe(
      map(() => this.form.getRawValue()),
      startWith(this.form.getRawValue()),
    ),
    { initialValue: this.form.getRawValue() },
  );

  protected readonly isValid = toSignal(
    this.form.statusChanges.pipe(
      map((status) => status === 'VALID'),
      startWith(this.form.valid),
    ),
    { initialValue: this.form.valid },
  );

  readonly electricAllowed = computed(() => this.value().pitchType !== 'Tent');

  readonly estimate = computed(() => {
    const v = this.value();
    return calculateEstimate(v.pitchType, v.electricHookUp, v.nights, v.dogs);
  });

  constructor() {
    this.syncElectricWithPitch(this.c.pitchType.value);
    this.c.pitchType.valueChanges
      .pipe(takeUntilDestroyed(this.destroyRef))
      .subscribe((pitch) => this.syncElectricWithPitch(pitch));
  }

  private syncElectricWithPitch(pitch: PitchType): void {
    const electric = this.c.electricHookUp;
    if (pitch === 'Tent') {
      electric.setValue(false);
      electric.disable();
    } else if (electric.disabled) {
      electric.enable();
    }
  }

  protected onSubmit(): void {
    this.form.markAllAsTouched();
    if (this.form.invalid) {
      return;
    }
    const raw = this.form.getRawValue();
    const estimate = calculateEstimate(raw.pitchType, raw.electricHookUp, raw.nights, raw.dogs);
    if (raw.nights === null || raw.dogs === null || estimate === null) {
      return;
    }
    this.booked.emit({ ...raw, nights: raw.nights, dogs: raw.dogs, estimate });
  }
}
```

### src/app/campsite-booking/campsite-booking.component.html

```html
<form [formGroup]="form" (ngSubmit)="onSubmit()" novalidate>
  <div>
    <label for="guestName">Guest name</label>
    <input id="guestName" type="text" formControlName="guestName" />
    @if (c.guestName.touched && c.guestName.invalid) {
      <div class="error" role="alert">
        @if (c.guestName.hasError('required')) {
          Guest name is required.
        } @else if (c.guestName.hasError('maxlength')) {
          Guest name must be 80 characters or fewer.
        }
      </div>
    }
  </div>

  <div>
    <label for="email">Email</label>
    <input id="email" type="email" formControlName="email" />
    @if (c.email.touched && c.email.invalid) {
      <div class="error" role="alert">
        @if (c.email.hasError('required')) {
          Email is required.
        } @else if (c.email.hasError('email')) {
          Enter a valid email address.
        }
      </div>
    }
  </div>

  <div>
    <label for="arrivalDate">Arrival date</label>
    <input id="arrivalDate" type="date" formControlName="arrivalDate" [attr.min]="minDate" />
    @if (c.arrivalDate.touched && c.arrivalDate.invalid) {
      <div class="error" role="alert">
        @if (c.arrivalDate.hasError('required')) {
          Arrival date is required.
        } @else if (c.arrivalDate.hasError('pastDate')) {
          Arrival date cannot be in the past.
        }
      </div>
    }
  </div>

  <div>
    <label for="nights">Nights</label>
    <input id="nights" type="number" formControlName="nights" min="1" max="14" step="1" />
    @if (c.nights.touched && c.nights.invalid) {
      <div class="error" role="alert">
        @if (c.nights.hasError('required')) {
          Number of nights is required.
        } @else if (c.nights.hasError('integer')) {
          Nights must be a whole number.
        } @else if (c.nights.hasError('min') || c.nights.hasError('max')) {
          Nights must be between 1 and 14.
        }
      </div>
    }
  </div>

  <div>
    <label for="pitchType">Pitch type</label>
    <select id="pitchType" formControlName="pitchType">
      @for (pitch of pitchTypes; track pitch) {
        <option [value]="pitch">{{ pitch }}</option>
      }
    </select>
  </div>

  <div>
    <label for="electricHookUp">
      <input id="electricHookUp" type="checkbox" formControlName="electricHookUp" />
      Electric hook-up
    </label>
    @if (!electricAllowed()) {
      <small>Electric hook-up is only available for caravans and motorhomes.</small>
    }
  </div>

  <div>
    <label for="dogs">Dogs</label>
    <input id="dogs" type="number" formControlName="dogs" min="0" max="2" step="1" />
    @if (c.dogs.touched && c.dogs.invalid) {
      <div class="error" role="alert">
        @if (c.dogs.hasError('required')) {
          Number of dogs is required.
        } @else if (c.dogs.hasError('integer')) {
          Dogs must be a whole number.
        } @else if (c.dogs.hasError('min') || c.dogs.hasError('max')) {
          Dogs must be between 0 and 2.
        }
      </div>
    }
  </div>

  <p class="estimate" data-testid="estimate">
    Estimated price:
    @if (estimate(); as total) {
      <strong>{{ total | currency: 'GBP' }}</strong>
    } @else {
      <strong>—</strong>
    }
  </p>

  <button type="submit" [disabled]="!isValid()">Book now</button>
</form>
```

### src/app/campsite-booking/campsite-booking.component.spec.ts

```ts
import { ComponentFixture, TestBed } from '@angular/core/testing';
import {
  BookingRequest,
  CampsiteBookingComponent,
  calculateEstimate,
  toIsoDate,
} from './campsite-booking.component';

describe('CampsiteBookingComponent', () => {
  let fixture: ComponentFixture<CampsiteBookingComponent>;
  let component: CampsiteBookingComponent;

  const today = (): string => toIsoDate(new Date());
  const daysFromNow = (days: number): string => {
    const d = new Date();
    d.setDate(d.getDate() + days);
    return toIsoDate(d);
  };

  const fillValid = (): void => {
    component.form.patchValue({
      guestName: 'Jane Walker',
      email: 'jane@example.com',
      arrivalDate: daysFromNow(3),
      nights: 3,
      pitchType: 'Tent',
      dogs: 0,
    });
    fixture.detectChanges();
  };

  const submitButton = (): HTMLButtonElement =>
    fixture.nativeElement.querySelector('button[type=submit]') as HTMLButtonElement;

  beforeEach(async () => {
    await TestBed.configureTestingModule({ imports: [CampsiteBookingComponent] }).compileComponents();
    fixture = TestBed.createComponent(CampsiteBookingComponent);
    component = fixture.componentInstance;
    fixture.detectChanges();
  });

  it('should create with an invalid form', () => {
    expect(component).toBeTruthy();
    expect(component.form.invalid).toBeTrue();
  });

  describe('guest name', () => {
    it('is required', () => {
      expect(component.form.controls.guestName.hasError('required')).toBeTrue();
    });

    it('accepts 80 characters and rejects 81', () => {
      const ctrl = component.form.controls.guestName;
      ctrl.setValue('a'.repeat(80));
      expect(ctrl.valid).toBeTrue();
      ctrl.setValue('a'.repeat(81));
      expect(ctrl.hasError('maxlength')).toBeTrue();
    });
  });

  describe('email', () => {
    it('is required', () => {
      expect(component.form.controls.email.hasError('required')).toBeTrue();
    });

    it('rejects an invalid email and accepts a valid one', () => {
      const ctrl = component.form.controls.email;
      ctrl.setValue('not-an-email');
      expect(ctrl.hasError('email')).toBeTrue();
      ctrl.setValue('a@b.co');
      expect(ctrl.valid).toBeTrue();
    });
  });

  describe('arrival date', () => {
    it('is required', () => {
      expect(component.form.controls.arrivalDate.hasError('required')).toBeTrue();
    });

    it('rejects a past date', () => {
      const ctrl = component.form.controls.arrivalDate;
      ctrl.setValue(daysFromNow(-1));
      expect(ctrl.hasError('pastDate')).toBeTrue();
    });

    it('accepts today and future dates', () => {
      const ctrl = component.form.controls.arrivalDate;
      ctrl.setValue(today());
      expect(ctrl.valid).toBeTrue();
      ctrl.setValue(daysFromNow(10));
      expect(ctrl.valid).toBeTrue();
    });
  });

  describe('nights', () => {
    it('is required', () => {
      expect(component.form.controls.nights.hasError('required')).toBeTrue();
    });

    it('enforces 1 to 14 whole nights', () => {
      const ctrl = component.form.controls.nights;
      ctrl.setValue(0);
      expect(ctrl.hasError('min')).toBeTrue();
      ctrl.setValue(15);
      expect(ctrl.hasError('max')).toBeTrue();
      ctrl.setValue(1.5);
      expect(ctrl.hasError('integer')).toBeTrue();
      ctrl.setValue(1);
      expect(ctrl.valid).toBeTrue();
      ctrl.setValue(14);
      expect(ctrl.valid).toBeTrue();
    });
  });

  describe('dogs', () => {
    it('defaults to 0 and is valid', () => {
      expect(component.form.controls.dogs.value).toBe(0);
      expect(component.form.controls.dogs.valid).toBeTrue();
    });

    it('enforces 0 to 2', () => {
      const ctrl = component.form.controls.dogs;
      ctrl.setValue(-1);
      expect(ctrl.hasError('min')).toBeTrue();
      ctrl.setValue(3);
      expect(ctrl.hasError('max')).toBeTrue();
      ctrl.setValue(2);
      expect(ctrl.valid).toBeTrue();
    });

    it('is invalid when empty', () => {
      component.form.controls.dogs.setValue(null);
      expect(component.form.controls.dogs.hasError('required')).toBeTrue();
    });
  });

  describe('electric hook-up', () => {
    it('is disabled for Tent by default', () => {
      expect(component.form.controls.electricHookUp.disabled).toBeTrue();
    });

    it('is enabled for Caravan and Motorhome', () => {
      component.form.controls.pitchType.setValue('Caravan');
      expect(component.form.controls.electricHookUp.enabled).toBeTrue();
      component.form.controls.pitchType.setValue('Motorhome');
      expect(component.form.controls.electricHookUp.enabled).toBeTrue();
    });

    it('is cleared and disabled when switching back to Tent', () => {
      component.form.controls.pitchType.setValue('Caravan');
      component.form.controls.electricHookUp.setValue(true);
      component.form.controls.pitchType.setValue('Tent');
      expect(component.form.controls.electricHookUp.value).toBeFalse();
      expect(component.form.controls.electricHookUp.disabled).toBeTrue();
    });

    it('renders the checkbox as disabled for Tent', () => {
      const checkbox = fixture.nativeElement.querySelector('#electricHookUp') as HTMLInputElement;
      expect(checkbox.disabled).toBeTrue();
      component.form.controls.pitchType.setValue('Caravan');
      fixture.detectChanges();
      expect(checkbox.disabled).toBeFalse();
    });
  });

  describe('price estimate', () => {
    it('is null until nights are valid', () => {
      expect(component.estimate()).toBeNull();
    });

    it('prices a Tent at £32/night', () => {
      component.form.patchValue({ nights: 3, pitchType: 'Tent', dogs: 0 });
      expect(component.estimate()).toBe(96);
    });

    it('prices Caravan and Motorhome at £40/night', () => {
      component.form.patchValue({ nights: 2, pitchType: 'Caravan' });
      expect(component.estimate()).toBe(80);
      component.form.patchValue({ pitchType: 'Motorhome' });
      expect(component.estimate()).toBe(80);
    });

    it('adds £5/night for electric hook-up', () => {
      component.form.patchValue({ nights: 2, pitchType: 'Caravan', electricHookUp: true });
      expect(component.estimate()).toBe(90);
    });

    it('adds £2.50 per dog per night', () => {
      component.form.patchValue({ nights: 4, pitchType: 'Tent', dogs: 2 });
      expect(component.estimate()).toBe((32 + 5) * 4);
    });

    it('combines all charges', () => {
      component.form.patchValue({ nights: 2, pitchType: 'Motorhome', electricHookUp: true, dogs: 2 });
      expect(component.estimate()).toBe((40 + 5 + 5) * 2);
    });

    it('drops the electric charge when switching to Tent', () => {
      component.form.patchValue({ nights: 1, pitchType: 'Caravan', electricHookUp: true });
      expect(component.estimate()).toBe(45);
      component.form.controls.pitchType.setValue('Tent');
      expect(component.estimate()).toBe(32);
    });

    it('is displayed in GBP', () => {
      component.form.patchValue({ nights: 3, pitchType: 'Tent' });
      fixture.detectChanges();
      const text = (fixture.nativeElement.querySelector('[data-testid=estimate]') as HTMLElement).textContent;
      expect(text).toContain('£96.00');
    });

    it('calculateEstimate ignores electric for Tent', () => {
      expect(calculateEstimate('Tent', true, 1, 0)).toBe(32);
    });

    it('calculateEstimate returns null for out-of-range input', () => {
      expect(calculateEstimate('Tent', false, 15, 0)).toBeNull();
      expect(calculateEstimate('Tent', false, 1, 3)).toBeNull();
    });
  });

  describe('submit', () => {
    it('is disabled until the form is valid', () => {
      expect(submitButton().disabled).toBeTrue();
      fillValid();
      expect(submitButton().disabled).toBeFalse();
    });

    it('is disabled again when the form becomes invalid', () => {
      fillValid();
      component.form.controls.email.setValue('bad');
      fixture.detectChanges();
      expect(submitButton().disabled).toBeTrue();
    });

    it('emits the booking with the estimate', () => {
      let emitted: BookingRequest | undefined;
      component.booked.subscribe((b) => (emitted = b));
      fillValid();
      component.form.patchValue({ pitchType: 'Caravan', electricHookUp: true, dogs: 1, nights: 2 });
      fixture.detectChanges();
      submitButton().click();
      expect(emitted).toEqual({
        guestName: 'Jane Walker',
        email: 'jane@example.com',
        arrivalDate: daysFromNow(3),
        nights: 2,
        pitchType: 'Caravan',
        electricHookUp: true,
        dogs: 1,
        estimate: (40 + 5 + 2.5) * 2,
      });
    });

    it('does not emit when invalid', () => {
      let emitted = false;
      component.booked.subscribe(() => (emitted = true));
      fixture.nativeElement.querySelector('form').dispatchEvent(new Event('submit'));
      expect(emitted).toBeFalse();
    });
  });
});
```