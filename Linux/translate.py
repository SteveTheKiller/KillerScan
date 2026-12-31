"""Translates KillerScan's WPF XAML into Linux/gen. Run it before every Linux build.
The translator itself is the family's, in Kit/wpf2ava.py; this file holds only what is KillerScan's."""
import os, re, sys
sys.dont_write_bytecode=True
sys.path.insert(0,os.path.join(os.path.dirname(os.path.abspath(__file__)),'Kit'))
import wpf2ava as w
w.configure(namespaces='xmlns:e="using:KillerScan.Engine"',row='e:NetworkDevice',
 rows={'HistoryList':'svc:ScanHistoryEntry','LocationsList':'local:LocationRow','WatchCardTemplate':'controls:WatchCard','{Binding Checks}':'controls:CheckRow','{Binding Events}':'controls:CardEvent',
  # A table's heading is its words. Avalonia leaves a template out whose type isn't what it gets.
  'AddressHead':'x:String','PlainHead':'x:String'})
CONTROLS={'WordmarkFont','WordmarkAccentFont','BrandSansFont','PrimaryButton','OutlineButton','BareButton','DarkTextBox','TextBox','DialogPickerTextBox','ComboBox','ComboBoxItem','DarkComboItem','DarkComboBox',
 'PickerPlaceRow','PickerRow','PickerName','PickerMeta','PickerViewBtn','PickerColBtn','RowTemplate','IconTemplate','DetailsTemplate','PanelStack','PanelListCols','PanelIconGrid','DarkDataGridRow','DarkDataGridCell',
 'RailButton','SmallGlyphButton','ChromeButton','ChromeCloseButton','SurfaceButton','SurfaceToggle','MenuGlyph','MenuIcon','CardMenu','CardSlot','CardLabel','CardCaptionWidth','CardQuickButton','CardSwatch','CardSegment','CardToggle','OverlayCloseButton',
 'ToolbarButton','CheckBox','RadioButton','ThemeRadio','ThemeCheck','AccentDot','PanelMenuItem','DialogCard','Card','DangerRed','WarningAmber','InfoBlue',
 'ScrollCueBase','ScrollTopCue','ScrollBottomCueBrush','ScrollBottomCue','ScrollLeftCueBrush','ScrollLeftCue','ScrollRightCue'}
APP={'PaneBevelOverlay','ThemedDataGridColumnHeader','ViewTabButton'}
def rows_are(body,table,row):
    """Says what a table's rows are in the cell templates written inside it, so their bindings are compiled."""
    at=body.index('x:Name="%s"'%table); end=body.index('</c:SharedDataGrid>',at); w.hand['typed table']+=1
    return body[:at]+body[at:end].replace('<DataTemplate>','<DataTemplate x:DataType="controls:%s">'%row)+body[end:]
def devices():
    p='Controls/ScanWorkspace'; body=w.control(w.begin(p))
    # Services rows are another type than devices, so the two pieces both tables share get a twin for that type.
    for key in('DeviceTypeCell','DeviceTypeCellStyle'):
        piece=re.search(r'      <(\w+) x:Key="%s".*?\n      </\1>\n'%key,body,re.S).group(0)
        twin=piece.replace(key,key.replace('Device','Service'),1).replace('x:DataType="e:NetworkDevice"','x:DataType="controls:ServiceRow"',1)
        if 'controls:ServiceRow' not in twin: raise SystemExit('translate: %s does not say what its rows are'%key)
        body=body.replace(piece,piece+twin,1); w.hand['twin for services']+=1
    at=body.index('x:Name="ServicesGrid"'); body=body[:at]+body[at:].replace('{StaticResource DeviceTypeCell','{StaticResource ServiceTypeCell')
    body=rows_are(body,'ServicesGrid','ServiceRow')
    # In WPF the strip over the scroll bar runs under all the titles, so its light line on the left never shows. Here it starts at the bar.
    first='<Style Selector="^:nth-child(1) /template/ Border#hdrLight">'
    if body.count(first)!=1: raise SystemExit('translate: the first title\'s light line is not where it was')
    body=body.replace(first,first.replace('^:nth-child(1) /template/ Border#hdrLight','^:nth-child(1) /template/ Border#hdrLight, ^#PART_TopRightCornerHeader /template/ Border#hdrLight')); w.hand['header corner']+=1
    w.write(p+'.axaml',body); w.hooks(p,'KillerScan.Controls','ScanWorkspace')
def history():
    p='Controls/HistoryWorkspace'; e=w.begin(p)
    # The ink is drawn by a Border here, so the page's own background moves to one just inside it.
    face=e.ownerDocument.createElement('Border')
    for k in('Background','controls:ThemeMotif.Part','controls:ThemeMotif.BaseBrush'): face.setAttribute(k,e.getAttribute(k)); e.removeAttribute(k)
    content=w.kids(e)[-1]; e.replaceChild(face,content); face.appendChild(content)
    w.write(p+'.axaml',rows_are(rows_are(rows_are(w.control(e),'HistoryChangesGrid','HistoryChangeRow'),'HistoryAllGrid','HistoryDeviceRow'),'HistorySpeedGrid','HistoryFigureRow'))
    w.hooks(p,'KillerScan.Controls','HistoryWorkspace',True)
def watch():
    p='Controls/NetworkToolsWindow'; e=w.begin(p)
    for t in list(e.getElementsByTagName('TextBlock')):
        if t.getAttribute('x:Name')=='Status':   # hidden while it has nothing to say
            for k in list(t.childNodes): t.removeChild(k)
            t.setAttribute('IsVisible','{Binding Text, RelativeSource={RelativeSource Self}, Converter={x:Static StringConverters.IsNotNullOrEmpty}}')
    for b in list(e.getElementsByTagName('Border')):
        if any(k.tagName=='Border.Style' and 'AlternationIndex' in k.toxml() for k in w.kids(b)):   # the row's place decides its stripe
            for k in w.kids(b):
                if k.tagName=='Border.Style': b.removeChild(k)
            b.setAttribute('Classes','stripe')
    stripe='<c:UserControl.Styles><Style Selector="ItemsControl > ContentPresenter:nth-child(even) Border.stripe"><Setter Property="Background" Value="{DynamicResource RowAltBrush}"/></Style></c:UserControl.Styles>\n'; w.hand['stripe']+=1
    w.write(p+'.axaml',w.control(e).replace('<c:UserControl.Resources>',stripe+'<c:UserControl.Resources>',1))
    w.hooks(p,'KillerScan.Controls','NetworkToolsWindow',True)
LOAD=w.load
def level(p):
    # Every Y="-5" lifts a wordmark. Its two fonts make a taller line here than in WPF, so it needs less lift to sit where Windows has it:
    # level with the title beside it in a dialog, and half a pixel higher in the main window's shorter bar.
    e=LOAD(p); lift='-1.1' if p.startswith('Shell/') else '-0.6'
    for t in e.getElementsByTagName('TranslateTransform'):
        if t.getAttribute('Y')=='-5': t.setAttribute('Y',lift); w.hand['wordmark lift']+=1
    return e
w.load=level
w.themes_and_languages()
w.run('Controls.xaml (used part)',lambda:w.dictionary('Controls/Controls.xaml',CONTROLS))
w.run('App.xaml (used part)',lambda:w.dictionary('App.xaml',APP,'AppStyles.axaml'))
w.run('ScanWorkspace.xaml',devices)
w.run('HistoryWorkspace.xaml',history)
w.run('NetworkToolsWindow.xaml',watch)
w.run('MainWindow.xaml',lambda:w.window('Shell/MainWindow'))
w.run('dialogs',lambda:[w.dialog('Controls/'+d) for d in('ConfirmDialog','InputDialog','HistorySettingsDialog','AppSettingsDialog','FileDialog','TerminalFontDialog')])
w.report()
