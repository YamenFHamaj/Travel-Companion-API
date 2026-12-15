# Reference-data attribution

## Visa requirements baseline

The scheduled `VisaRequirementReferenceRefreshWorker` imports only records marked as tier-1 government sources from [Visa Map open data](https://visamap.app/data/).

- Attribution: **Visa Map (visamap.app), Micky Dollimore**.
- Licence: free to reuse with attribution; individual linked sources retain their own terms.
- Wikipedia-derived and non-government-source rows are not imported.
- The data is a reference baseline, not legal or immigration advice. Imported records are stored as `SourceCited`, not `Verified`; users must open the linked government source before travel.

## Country languages and calling codes

The scheduled `TravelGuideReferenceRefreshWorker` imports official languages and international calling codes from [mledoze/countries](https://github.com/mledoze/countries) at most once every 7 days.

- Attribution: **mledoze/countries contributors**.
- Licence: [Open Database License (ODbL) 1.0](https://github.com/mledoze/countries/blob/master/LICENSE); the attribution must remain visible where the data is shown.
- Only `languages` and `idd` are imported. Payment, transport and culture guidance remain general placeholders and are labelled as such in the UI.
