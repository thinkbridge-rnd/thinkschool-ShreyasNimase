# Signal Forms compared with reactive forms

**Angular 21.2, experimental.** Signal Forms may change between releases, so check these points again after an upgrade.

We built the create-quote form twice, with the same limits, messages and accessibility. The project keeps the reactive version.

## Where Signal Forms was simpler

- The model is one signal, so character counts are plain `computed()` values. The reactive form needs `toSignal(valueChanges)` for each field.
- `submit()` marks every field as touched and refuses a second run while one is in progress. The reactive form tracks `submitted` and `submitting` itself.
- Server errors returned from the submit action attach to a field and clear when its value changes.
- The submitting state comes from the form, with no flag to set and reset.

## Where it was rough

- The built-in `required` and `maxLength` do not trim: `"   "` passes `required`, and `"a"` followed by five spaces fails a limit of 5. We had to write our own rule with `validate()`.
- It adds no ARIA attributes and no `ng-*` classes, so `aria-invalid` and `aria-describedby` are written by hand. The reactive form writes these by hand too, but does get the classes.
- The submit action must return a Promise, so the HTTP call is wrapped with `firstValueFrom`.
- Tests need one extra tick after flushing the request. `fixture.whenStable()` alone is not enough.
- The API is experimental and its names have changed between releases, so examples found elsewhere may not match the installed version.
