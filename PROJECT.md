# Komora

A local-first mobile inventory app that helps you photograph, tag, and organize your belongings across any storage space — from cellars to closets.

The name comes from Ukrainian *комора*, a pantry or storeroom: **Komora** in English and German, **Комора** in Ukrainian. "Storage" was its working name and is still the name of the code and the repo.

## Overview

Komora helps you keep track of everything you own and where it's stored. Take a photo, add a description and tags, assign it to a location, and find it later with search. All data stays on your device — no cloud, no accounts, complete privacy.

Roadmap and build status live in [Linear](https://linear.app/melnyk/project/storage-25af39369510) (`VOL-*` issues). This document covers product scope — what is in and out — and changes only when scope does.

## Problem Statement

People accumulate belongings across multiple storage spaces — basements, attics, closets, garages, sheds, storage units. Over time, it becomes impossible to remember what's stored where. This leads to:

- Buying duplicates of items you already own
- Wasting time searching for things
- Forgetting valuable items exist
- Difficulty with home inventory for insurance
- Chaos when moving or reorganizing

## Solution

A simple mobile app that makes cataloging possessions effortless:

1. **Snap** — Take a photo of any item
2. **Describe** — Add a name, description, and tags
3. **Organize** — Assign to a location
4. **Find** — Search your inventory anytime

## Core Features (MVP)

### Item Management
- Multiple photos per item (up to ten), captured in-app or imported from the gallery, with one chosen as the primary
- Snap: start a new item from the camera, taking its photos first
- Name and description (manual entry)
- Tags as reusable named entities shared across items, each with its own colour, up to five per item
- Quantity (with stepper control)
- Read-only detail view for an item, with its photos at full width; move, edit and delete start there

### Location System
- Locations support nesting (flat or hierarchical, e.g. "Garage" → "Shelf 2")
- Optional location description, previewed on one line in lists and matched by location search
- Optional photo per location (one)
- Assign item to a location, and move items and locations later
- A location's page shows the locations inside it, then its items
- Add an item directly from a location's page or its edit screen
- One create screen for both items and locations, with a switch between the two; whatever is made goes in the location being viewed by default
- Deleting a location with something inside asks what happens to it: moved up a level, or deleted with it

### Home
- How much is stored, the items added lately, and the top-level locations

### Search & Discovery
- One search box across name, description and tags (LIKE-based)
- Filters: in a location (including everything inside it), and by one or more tags, all of which must hold
- Results as items and locations; recent searches are remembered

### Language & Appearance
- Interface in English, Ukrainian and German, following the phone's language or Android 13's per-app language setting
- Light and dark theme, following the phone's setting

### Privacy & Data
- All data stored locally on device
- No internet connection required
- No user accounts

## Planned (Post-MVP)

- On-device AI category suggestion from photo
- Export/import for backup

## Technical Stack

| Component | Technology |
|-----------|------------|
| Framework | .NET MAUI |
| Language | C# |
| UI | XAML, MVVM (CommunityToolkit.Mvvm) |
| Database | SQLite + Entity Framework Core |
| AI/ML | ML.NET / ONNX Runtime (post-MVP) |
| Camera | CommunityToolkit.Maui.Camera |

## Target Platforms

- Android (primary)
- iOS (secondary)

## License

GPL-3.0 (see `LICENSE`)
