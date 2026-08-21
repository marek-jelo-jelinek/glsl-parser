# Changelog

All notable changes to this project will be documented in this file.

The format is based on [Keep a Changelog](https://keepachangelog.com/en/1.1.0/),
and this project adheres to [Semantic Versioning](https://semver.org/spec/v2.0.0.html).

## [Unreleased]

### Changed

- Renamed the package/namespace from `GlslParser` to `Tesearis.GlslParser`.

## [1.0.0] - 2026-08-21

### Added

- Initial release: a standalone GLSL/GLSL ES lexer, preprocessor, recursive-descent parser and
  immutable typed syntax tree, targeting GLSL ES 1.00/3.00 plus a compatible desktop GLSL
  ~1.20/1.50 subset.