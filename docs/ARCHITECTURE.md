# Notchy Reimagined - Architecture Documentation

## 1. High-Level Overview
The application follows a modular MVVM architecture with clear separation of concerns:

- **Presentation Layer**: XAML-based UI with Island component and settings windows
- **Domain Layer**: Business logic, models, and state management
- **Infrastructure Layer**: Windows API integration, services, and utilities

## 2. Project Structure

```
NotchyReimagined/
│
├── src/
│   ├── App/
│   │   ├── MainWindow.xaml (main application window)
│   │   └── App.xaml (application resources)
│   │
│   ├── Core/
│   │   ├── Interfaces/        # Service contracts
│   │   ├── Models/            # Data models
│   │   ├── Events/            # Event definitions
│   │   └── StateManagement/   # ViewModel base classes, state handling
│   │
│   ├── Island/
│   │   ├── Views/             # Island control implementation
│   │   ├── ViewModels/        # Island state management
│   │   ├── Animations/        # Animation logic and effects
│   │   └── Controllers/       # Island behavior logic
│   │
│   ├── Features/
│   │   ├── Notifications/     # Notification system
│   │   ├── Media/             # Media controls and GSMTC integration
│   │   ├── Battery/           # Battery and power monitoring
│   │   ├── Audio/             # Audio controls and system integration
│   │   ├── Network/           # Network activity monitoring
│   │   ├── Clipboard/         # Clipboard notifications
│   │   └── SystemMonitoring/  # System information (CPU, RAM, etc.)
│   │
│   ├── Platform/
│   │   ├── Windows/           # Windows-specific implementations
│   │   ├── Startup/           # Startup and registration
│   │   ├── MultiMonitor/      # Multi-display handling
│   │   └── NativeInterop/     # Windows API interop services
│   │
│   ├── Settings/
│   │   ├── SettingsViewModel/ # Settings management
│   │   └── SettingsView.xaml  # Settings interface
│   │
│   ├── Tray/
│   │   ├── TrayIconViewModel/ # System tray management
│   │   └── TrayIcon.xaml      # Tray icon implementation
│   │
│   └── Infrastructure/
│       ├── Services/          # Core services (notification, media, etc.)
│       ├── Utils/             # Utility functions
│       └── Constants/         # Shared constants and enums
│
├── tests/
│   ├── UnitTests/             # Unit tests for individual components
│   └── IntegrationTests/      # Integration tests for system interactions
│
├── assets/
│   ├── Images/                # Icons, artwork, etc.
│   └── Styles/                # XAML styles and templates
│
├── docs/
│   ├── REVERSE_ENGINEERING.md # Research documentation
│   ├── ARCHITECTURE.md      # Current architecture documentation
│   ├── FEATURE_MATRIX.md    # Feature implementation status
│   └── BUILD_GUIDE.md       # Build and deployment instructions
│
└── README.md
```

## 3. Technology Stack
- **Framework**: .NET 10 with WPF
- **UI**: XAML with modern WinUI 3 styling
- **Data Persistence**: SQLite for settings and state
- **Package Management**: NuGet
- **Build System**: MSBuild with GitHub Actions
- **Testing**: xUnit and MSTest

## 4. Key Components

### 4.1 Island Control
- **IslandWindow**: Main pill-shaped window (top-center)
- **IslandStateManager**: Manages expand/collapse states
- **IslandAnimation**: Handles smooth transitions
- **IslandContent**: Dynamic content area with adaptive sizing

### 4.2 Notification System
- **NotificationService**: Manages Windows notifications
- **NotificationManager**: Handles notification grouping and history
- **NotificationRenderer**: Converts notifications to Island-compatible format

### 4.3 Media Controls
- **MediaService**: Integrates with GSMTC for media control
- **MediaSessionMonitor**: Watches for media changes across apps
- **MediaControlView**: UI component for media controls

### 4.4 System Monitoring
- **SystemMonitorService**: Base service for system information
- **BatteryMonitor**: Battery status and alerts
- **NetworkMonitor**: Network activity tracking
- **AudioMonitor**: Volume and audio device management

## 5. State Management
The application uses a state-driven architecture with:
- **ViewModelBase**: Base class for all ViewModels
- **IStateService**: Interface for state management
- **StatePattern**: State pattern for Island states (Hidden, Compact, Expanded)
- **EventAggregator**: For inter-component communication

## 6. Windows Integration Strategy
- Use Windows App SDK for modern API access
- Implement GSMTC for media control integration
- Use Windows Notification API for native notifications
- Leverage Windows.Startup for auto-launch registration
- Implement proper DPI scaling and responsive layout