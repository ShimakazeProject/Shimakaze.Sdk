# 支持的语法

## 目录

- [条件编译指令](#条件编译指令)
- [`#pragma` 指令](#pragma-指令)
- [`$` 占位符追加](#-占位符追加)
- [变量系统](#变量系统)
- [模板](#模板)

---

## 条件编译指令

预处理器在词法与语法之间按宏集合求值条件表达式，并剔除未生效内容。

### `#if` / `#elif` / `#else` / `#endif`

```ini
#if DEBUG
DebugKey=1
#elif V1
V1Key=1
#else
ReleaseKey=1
#endif
```

- 表达式仅支持：标识符、`!`、`&&`、`||`、括号。
- 未在 `--defines=A,B,C` 中列出的标识符一律为假。
- CLI 通过 `--defines=A,B,C` 传入宏集合。

### `#region` / `#endregion`

```ini
#region Units
[Infantry]
...
#endregion
```

- 仅参与结构配对，不影响是否生效（与 C# 的 `#region` 一致）。

---

## `#pragma` 指令

### `#pragma priority <n>`

覆盖式合并时，priority 越大越靠后（越后被读、越覆盖先到者）。默认 `0`。

```ini
#pragma priority 10
[A]
Key=from-high-priority
```

### `#pragma <enable|disable> template`

控制后续 `$` 开头的节是否被识别为模板。不成对——写到哪算哪，作用域到文件末尾或下一个同指令。

```ini
#pragma disable template
[$RealUnit]        ; 是普通 entity，不是模板
Name=MyUnit
#pragma enable template
```

- 默认状态：`enable`（`$` 开头节是模板）。

---

## `$` 占位符追加

`$` 是当前最终值占位符（仅当后面跟非词字符时成立）。

```ini
[A]
Owner=A,B,C
[A]
Owner=$,D          ; → Owner=A,B,C,D
```

- 当前值被 `$null` 删除时，结果为 `,D`（保留前导分隔符）。
- 一律按字符串拼接，不解析集合。

---

## 变量系统

所有数据先读完入符号表，再做真实值替换。

### 四种路径

| 写法 | 含义 |
|---|---|
| `$Group::Section.Key` | 跨 Group 跨 Section |
| `$Section.Key` | 同 Group 跨 Section |
| `$Key` | 同 Section |
| `$Group::Key` | 跨 Group，该 Group 下同名 Section |

### 词法规则

- **花括号**：`${Expr}` 强制结束位置。
  ```ini
  A=123
  B=${A}.456        ; → B=123.456（避免被贪婪吃成 A.456）
  ```
- **无花括号**：Group 段允许多段 `::`；吃过 `.` 后进入 Section/Key 段，不再吃 `::`。
- **裸 `$`**（后跟 `,` `=` `;` 空格 行尾）= 当前值占位符。

### 常量

| 写法 | 结果 |
|---|---|
| `$null` | null（用于删除 key） |

布尔判定：字符串以 `f`/`F`/`n`/`N`/`0` 开头为 false，其余非空为 true。

---

## 模板

```ini
[$Temp1] : where Techlevel >= 0
    Owner=$,D
```

- 节名以 `$` 开头即为模板（受 `#pragma enable|disable template` 控制）。
- `: where Expr` 可选；不写则对当前 Group 所有节生效。
- 模板应用后从符号表剔除，不进入 Emit；但模板属性的行号保留，诊断指向模板原位置。

### 模板键值对附带模板名

模板 body 里的每个键值对都记下它来自哪个模板（`PropertyModel.TemplateName`，
形如 `$Temp1`，含 `$` 前缀、保留源文本大小写）。

- 该 key 被应用（覆盖或新增）到目标节后，目标节里的属性**仍然带着这个模板名**。
- 目标节自己写的 key、非模板注入的 key，`TemplateName` 为 `null`。
- 用途：Emit / 诊断能追溯"这个值是哪条模板改的"，而不只是靠源位置反推。
- 注：`MergePass` 合并同名模板时，后合并进来的属性沿用其来源模板名。

### where 里的节名引用：`$Section.Id`

`where` 表达式里用 **`$Section.Id`** 取"当前被评估节"自己的节名（`Id` 是虚拟 key）。

```ini
[$InfantryBuff] : where $Section.Id.StartsWith("INF")
    Owner=$,D
```

- `$Section` 指**当前被评估的目标节自身**（不是模板节）。
- `.Id` 求值得到该节的名称（`EntityModel.Name`）。
- 模板**自己的名字**（`$InfantryBuff` 之类）在 `ini` 里**没有任何办法**取到：
  模板名只存在于编译期内部（`EntityModel.Name` 的 `$` 前缀形式），不暴露成可求值的值。
- 旧写法 `$Id`（单独一个 `$Id`）**已废弃**，请改用 `$Section.Id`。

### where 运算符

| 类别 | 写法 |
|---|---|
| 比较 | `>` `<` `>=` `<=` `==` `!=` |
| 逻辑 | `&&` `\|\|` `!` `()` |
| 方法（PascalCase） | `xxx.Contains(y)` / `xxx.StartsWith(y)` / `xxx.EndsWith(y)` / `xxx.Trim()` |
| 函数 | `exists(xxx)` |
| 类型 | `is Entity` / `is Registry` / `is Global` / `is EnumSection` / `is Unknown` |
| 节名 | `$Section.Id`（虚拟 key，指向**当前被评估节**的节名） |
| 可选链 | `xxx?.Method(y)` |

### null 语义

- 属性不存在 + `.` → NullReferenceError。
- 属性不存在 + `?.` → 短路为 null。
- `null == null` → true；`null == 非null` → false；`null != 非null` → true。
- 空字符串 `""` 不是 null，可以正常调用 `.trim()`。
- `null` 落条件 → false；`!null` → true。
