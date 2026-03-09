# DrawingStudio - 专业绘图软件

DrawingStudio 是一个基于 .NET WPF 的专业绘图应用程序，支持CAD格式导入导出、多层管理、专业绘图工具等功能，适用于工程制图、设计绘图等场景。

## 项目概述

DrawingStudio 是一个现代化的绘图软件，采用模块化架构设计，集成了丰富的绘图工具和功能，支持与DXF等CAD格式的互操作。

### 主要特性

- **丰富的绘图工具**：支持直线、圆形、圆弧、矩形、多段线、文字等基本图形元素
- **CAD格式支持**：支持DXF格式的导入和导出
- **分层管理**：支持图层管理，便于组织和控制图形元素
- **标注功能**：提供线性标注等专业测量功能
- **模块化架构**：采用Prism框架实现模块化设计
- **现代化UI**：基于WPF的现代化用户界面

## 技术架构

### 项目结构

```
DrawingStudio/
├── DrawingStudio.App/          # 应用程序入口和主窗口
├── DrawingStudio.Core/         # 核心模型、命令和服务
├── DrawingStudio.Infrastructure/ # 基础设施组件
├── DrawingStudio.Modules.Canvas/ # 画布模块
├── DrawingStudio.Modules.Layers/ # 图层管理模块
├── DrawingStudio.Modules.Property/ # 属性面板模块
└── DrawingStudio.Modules.Toolbar/  # 工具栏模块
```

### 核心技术

- **.NET 8.0** - 运行时框架
- **WPF** - 用户界面框架
- **Prism** - MVVM框架和模块化架构
- **netDxf** - DXF格式支持
- **SkiaSharp** - 渲染引擎

### 模块说明

#### 1. DrawingStudio.App
- 应用程序入口点
- 主窗口和Shell设计
- 应用程序生命周期管理

#### 2. DrawingStudio.Core
- **Models** - 数据模型定义（文档、图层、元素等）
- **Commands** - 命令系统
- **Events** - 事件系统
- **Elements** - 各种绘图元素定义

#### 3. DrawingStudio.Infrastructure
- **Services** - 基础服务（命令历史、文档服务、选择服务等）
- **Rendering** - 渲染组件

#### 4. DrawingStudio.Modules
- **Canvas** - 画布和绘图工具
- **Layers** - 图层管理界面
- **Property** - 属性面板
- **Toolbar** - 工具栏和命令界面

## 功能特性

### 绘图工具

- **直线工具** - 绘制直线段
- **圆形工具** - 绘制圆形
- **圆弧工具** - 绘制圆弧
- **矩形工具** - 绘制矩形
- **多段线工具** - 绘制复杂多段线
- **文字工具** - 添加文字注释
- **线性标注** - 尺寸标注功能

### 图层管理

- 支持多个图层
- 每个图层可独立设置颜色
- 图层可见性控制
- 图层锁定功能

### 文件操作

- **新建文档** - 创建新的绘图文档
- **打开文档** - 支持DXF格式
- **保存文档** - 保存为DXF格式
- **导入导出** - 支持多种CAD格式

### 用户界面

- **Ribbon工具栏** - 现代化的Ribbon界面
- **图层面板** - 直观的图层管理
- **属性面板** - 实时修改元素属性
- **画布区域** - 高性能绘图区域

## 安装与运行

### 系统要求

- Windows 10 或更高版本
- .NET 8.0 运行时
- 支持WPF的图形硬件

### 开发环境要求

- Visual Studio 2022 或更高版本
- .NET 8.0 SDK
- Git for Windows

### 构建步骤

1. 克隆项目代码：
   ```bash
   git clone <repository-url>
   cd DrawingStudio
   ```

2. 还原NuGet包：
   ```bash
   dotnet restore
   ```

3. 构建项目：
   ```bash
   dotnet build
   ```

4. 运行应用程序：
   ```bash
   dotnet run --project DrawingStudio.App
   ```

## 使用说明

### 基本操作

1. **创建新文档**：点击"文件" -> "新建"
2. **选择工具**：在工具栏中选择需要的绘图工具
3. **绘制图形**：在画布上点击或拖拽来绘制图形
4. **图层管理**：在图层面板中管理图层
5. **保存文件**：点击"文件" -> "保存"

### 绘图工具使用

- **选择工具**：用于选择和编辑已有的图形元素
- **直线工具**：点击起点，然后点击终点
- **圆形工具**：点击圆心，拖拽设置半径
- **矩形工具**：拖拽创建矩形
- **文字工具**：点击位置，输入文字内容

### 图层管理

- 可以创建多个图层来组织图形元素
- 每个图层可以设置不同的颜色
- 可以控制图层的可见性和锁定状态

## 开发指南

### 代码结构

项目遵循MVVM模式和Prism框架的最佳实践：

- **Model** - 数据模型定义
- **View** - 用户界面定义（XAML）
- **ViewModel** - 业务逻辑和数据绑定
- **Service** - 业务服务实现

### 扩展开发

要添加新的绘图工具或功能，可以：

1. 在`DrawingStudio.Core.Models.Elements`中定义新的元素类型
2. 在`DrawingStudio.Modules.Canvas.Tools`中添加对应的工具实现
3. 在渲染器中添加绘制逻辑
4. 在UI中添加相应的工具按钮

## 贡献指南

欢迎提交Issue和Pull Request来改进项目。

### 代码规范

- 遵循.NET C# 编码规范
- 使用有意义的命名
- 添加必要的注释
- 保持代码的可读性和可维护性

## 许可证

本项目采用 [LICENSE] 许可证。

## 联系方式

如有问题或建议，请通过以下方式联系：
- 提交Issue
- 发送邮件 [email@example.com]

## 更新日志

### v1.0.0
- 初始版本发布
- 支持基本绘图功能
- 支持DXF格式导入导出
- 实现图层管理功能