# Changelog

## 1.0.0

- Initial release.
- Fixes cyclical missions being rejected as "cannot lift this payload" when more
  than one resource is selected: the launch vehicle's capacity is now spread
  across every resource row instead of only the first.
- Fixed-weight cargo (space modules, crew, fuel and life-support cargo) keeps its
  real weight, so genuinely overloaded plans still fail.
- Keeps a 0.001 t margin so floating-point equality does not flip the check.
