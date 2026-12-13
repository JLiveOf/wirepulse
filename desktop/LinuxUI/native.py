#!/usr/bin/python3
"""Native GTK 3 companion. The renderer owns all settings, assets and scene history."""
import argparse, concurrent.futures, json, math, mmap, os, pathlib, socket, struct, sys, time, uuid
import gi
gi.require_version('Gtk', '3.0')
from gi.repository import Gtk, Gdk, Gio, GLib, Pango, GdkPixbuf
ROOT = pathlib.Path(__file__).resolve().parent.parent
ICONS={'Estadísticas técnicas':'utilities-system-monitor-symbolic','Zona de peligro':'dialog-warning-symbolic','Audio':'audio-volume-high-symbolic','Fondo':'image-x-generic-symbolic','Fondo animado':'starred-symbolic','Orbe':'web-browser-symbolic','Espectro':'view-sort-ascending-symbolic','Tarjeta':'audio-x-generic-symbolic','Conexiones de terceros':'network-workgroup-symbolic','Reloj':'preferences-system-time-symbolic','Rendimiento':'preferences-system-symbolic','Inicio':'system-shutdown-symbolic'}
GROUPS = ['Audio','Conexiones de terceros','Rendimiento','Estadísticas técnicas','Inicio','Zona de peligro']
LAYOUT = {'sphereX','sphereY','radius','spectrumX','spectrumY','spectrumWidth','spectrumHeight','cardX','cardY','cardscale','clockX','clockY','clocksize'}
MEDIA = ['*.png','*.jpg','*.jpeg','*.webp','*.bmp','*.gif','*.mp4','*.m4v','*.mov','*.wmv','*.avi','*.webm','*.mkv']
class Companion:
 def __init__(self,args):
  self.args=args;self.owner_pid=os.getppid();self.state={};self.language='es';self.catalog=json.loads((ROOT/'Assets/en.json').read_text());self.covered=set();self.inflight=0;self.pool=concurrent.futures.ThreadPoolExecutor(max_workers=1);self.busy=False;self.pending={};self.widgets={};self.profile='';self.group='Audio';self.selected=None;self.item_ids=[];self.finished=False;self.finishing=False;self.test_finishing=False;self.loading=False;self.phase='intro';self.started=time.monotonic();self.expanding=False;self.expanded=False;self.editor_hidden=False;self.focus_stamp=None
  self.window=Gtk.Window(title='WirePulse');self.window.set_icon_from_file(str(ROOT/'Assets/WirePulse.png'));self.window.set_default_size(880,650);self.window.connect('delete-event',self.close)
  self.box=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=0);self.window.add(self.box)
  if args.mode=='experience':
   self.window.set_default_size(620,640);self.window.set_keep_above(True);self.window.set_resizable(True);self.header=Gtk.HeaderBar();self.header.set_show_close_button(True);brand=Gtk.Box(spacing=10);self.pack(brand,Gtk.Image.new_from_pixbuf(GdkPixbuf.Pixbuf.new_from_file_at_scale(str(ROOT/'Assets/WirePulse.png'),32,32,True)));self.pack(brand,self.label('WirePulse',16));self.header.pack_start(brand);self.window.set_titlebar(self.header)
  self.window.set_position(Gtk.WindowPosition.CENTER);self.rpc('get' if args.mode!='editor' else 'editor-get',self.loaded)
  GLib.timeout_add(50,self.flush);GLib.timeout_add(250,self.poll);GLib.timeout_add(250,self.focus)
 def t(self,text):return self.catalog.get(str(text),str(text)) if self.language=='en' else str(text)
 def rpc(self,op,done=None,**values):
  self.inflight+=1;values['op']=op
  if self.args.mode=='settings':values.setdefault('profile',self.profile)
  def work():
   with socket.socket(socket.AF_UNIX) as s:
    s.settimeout(180 if op=='editor-background-media' else 12);s.connect(self.args.socket);s.sendall((json.dumps(values,ensure_ascii=False)+'\n').encode());reply=s.makefile('rb').readline(4_000_000)
   result=json.loads(reply)
   if 'error' in result:raise RuntimeError(result['error'])
   return result
  future=self.pool.submit(work)
  def completed(f):
   def apply():
    self.inflight=max(0,self.inflight-1)
    try:
     result=f.result()
     if done:done(result)
    except Exception as error:self.error(str(error))
    return False
   GLib.idle_add(apply)
  future.add_done_callback(completed)
 def command(self,op,refresh=False,**values):
  if op not in ('set','gradient','editor-style','editor-property','get','editor-get'):self.flush(True)
  self.rpc(op,lambda s:self.apply(s,refresh),**values)
 def change_display_layout_mode(self,switch,*_):
  if self.loading:return
  independent=switch.get_active()
  self.loading=True
  switch.set_active(bool(self.state.get('independent',False)))
  self.loading=False
  dialog=Gtk.MessageDialog(transient_for=self.window,modal=True,message_type=Gtk.MessageType.QUESTION,buttons=Gtk.ButtonsType.NONE,text=self.t('Diseño de las pantallas'))
  dialog.format_secondary_text(self.t('Elige cómo iniciar las pantallas secundarias. Se guardará una copia de los diseños actuales.' if independent else 'Usar el diseño de la pantalla seleccionada en todas las pantallas. Se guardará una copia de los diseños actuales.'))
  dialog.add_button(self.t('Cancelar'),Gtk.ResponseType.CANCEL)
  if independent:dialog.add_button(self.t('Empezar vacías'),Gtk.ResponseType.NO)
  dialog.add_button(self.t('Copiar diseño' if independent else 'Usar diseño seleccionado'),Gtk.ResponseType.YES)
  dialog.set_default_response(Gtk.ResponseType.CANCEL)
  result=dialog.run()
  dialog.destroy()
  if result in (Gtk.ResponseType.YES,Gtk.ResponseType.NO):
   self.command('display-layout-mode',True,value=('copy' if result==Gtk.ResponseType.YES else 'empty') if independent else 'merge')
 def defer(self,op,**values):
  if self.args.mode=='settings':values.setdefault('profile',self.profile)
  self.pending[(op,values.get('key',''))]=(op,values)
 def flush(self,force=False):
  if self.inflight and not force:return not self.finished
  pending,self.pending=self.pending,{}
  for op,values in pending.values():self.command(op,**values)
  return not self.finished
 def focus(self):
  path=pathlib.Path(self.args.socket).parent/('focus-'+self.args.mode)
  try:
   stamp=path.read_text()
   if stamp!=self.focus_stamp:self.focus_stamp=stamp;self.window.present()
  except OSError:pass
  return not self.finished
 def poll(self):
  if os.getppid()!=self.owner_pid:self.destroy();return False
  if self.finished:return False
  if self.test_finishing:return True
  if self.busy or self.inflight:return True
  self.busy=True
  def received(s):self.busy=False;self.apply(s)
  self.rpc('editor-get' if self.args.mode=='editor' else 'get',received);return True
 def apply(self,s,rebuild=False):
  previous=self.state;old_scene=self.target().get('scene') if self.args.mode=='settings' else None;self.state=s;self.language=s.get('language',self.language)
  if self.args.mode=='settings':
   if rebuild or previous.get('independent')!=s.get('independent') or list(previous.get('displays',{}))!=list(s.get('displays',{})):self.build_settings()
   elif old_scene!=self.target().get('scene'):self.build_page()
   for key,value in [('audio',s.get('audio','')),('media',s.get('media','')),('updates',s.get('updates',{}).get('status','')),('performance','\n'.join(f"{p['name']}: {p['fps']:.0f} FPS / {p['target']:.0f} · {p['drawMs']:.2f} ms · {p['backend']}" for p in s.get('performance',[]))),('tempo',f"{s.get('bpm',0):.0f} BPM" if s.get('bpm',0)>0 else ('Esperando un ritmo estable' if s.get('estimateBpm',True) else 'Estimación de BPM desactivada'))]:
    if key in self.widgets:self.widgets[key].set_text(self.t(value))
   if 'health_title' in self.widgets:self.update_health()
   if 'bluetooth_selector' in self.widgets:self.update_bluetooth()
   if 'fft' in self.widgets:
    rate=s.get('sampleRate',0);fft=s.get('fft',0);self.widgets['fft'].set_text(f"64 bands · FFT {fft} · {rate} Hz · {rate/fft if fft else 0:.2f} Hz/bin" if self.language=='en' else f"64 bandas · FFT {fft} · {rate} Hz · {rate/fft if fft else 0:.2f} Hz/bin")
   if 'capture' in self.widgets:self.widgets['capture'].set_label(self.t('Detener captura' if s.get('audioRunning') else 'Activar audio del sistema'))
   if 'meters' in self.widgets:self.widgets['meters'].queue_draw()
  elif self.args.mode=='editor':
   if not s.get('open',False):self.destroy();return
   self.update_layers()
   self.update_tutorial()
   selected=s.get('selectedId')
   if rebuild or selected!=self.selected:self.selected=selected;self.build_properties()
   if s.get('closeRequested'):self.cancel_editor()
  elif self.phase=='update' and s.get('handedOff'):self.destroy()
  elif self.phase=='update' and 'status' in self.widgets:
   self.widgets['status'].set_text(self.t(s.get('status','')));self.widgets['progress'].set_fraction(min(1,max(0,s.get('progress',0))))
   self.widgets['actions'].set_sensitive(not s.get('installing',False))
 def loaded(self,s):
  self.state=s;self.language=s.get('language','es')
  if self.args.mode=='settings':self.build_settings()
  elif self.args.mode=='editor':self.build_editor()
  else:self.build_experience()
  self.window.show_all();self.fit_window();self.window.present()
  if self.args.test_output:GLib.timeout_add(600,self.smoke)
 def fit_window(self):
  display=self.window.get_display();native=self.window.get_window();monitor=display.get_monitor_at_window(native) if native else display.get_primary_monitor();area=monitor.get_workarea()
  width,height=(620,640) if self.args.mode=='experience' and self.expanded else self.window.get_size();self.window.resize(min(width,max(300,area.width-32)),min(height,max(260,area.height-64)))
  if self.args.mode!='editor':self.window.move(area.x+max(0,(area.width-min(width,area.width-32))//2),area.y+max(0,(area.height-min(height,area.height-64))//2))
 def clear(self,box):
  for child in box.get_children():box.remove(child)
 def label(self,text,size=None,dim=False):
  label=Gtk.Label(label=self.t(text),xalign=0);label.set_line_wrap(True);label.set_line_wrap_mode(Pango.WrapMode.WORD_CHAR);label.set_max_width_chars(68)
  if size:
   attrs=Pango.AttrList();attrs.insert(Pango.attr_size_new_absolute(size*Pango.SCALE));attrs.insert(Pango.attr_weight_new(Pango.Weight.BOLD));label.set_attributes(attrs)
  if dim:label.get_style_context().add_class('dim-label')
  return label
 def button(self,text,action,icon=None):
  b=Gtk.Button.new_with_label(self.t(text));b.connect('clicked',lambda *_:action())
  if icon:b.set_image(Gtk.Image.new_from_icon_name(icon,Gtk.IconSize.BUTTON));b.set_always_show_image(True)
  return b
 def pack(self,box,child,expand=False):box.pack_start(child,expand,expand,0);return child
 def row(self,box,title,widget):
  row=Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL,spacing=16);row.pack_start(self.label(title),True,True,0);row.pack_end(widget,False,False,0);box.pack_start(row,False,False,0);return widget
 def section(self,box,title):
  outer=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12);outer.set_margin_top(14);outer.set_margin_bottom(4);self.pack(outer,self.label(title,13));inner=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12);self.pack(outer,inner);self.pack(box,outer);return inner
 def toggle(self,box,title,value,change):
  w=Gtk.Switch();w.set_active(bool(value));w.connect('notify::active',lambda *_:change(w.get_active()) if not self.loading else None);self.row(box,title,w);return w
 def choice(self,box,title,values,value,change,labels=None):
  w=Gtk.ComboBoxText()
  for key,label in zip(values,labels or values):w.append(str(key),self.t(label))
  w.set_active_id(str(value));w.connect('changed',lambda *_:change(w.get_active_id()) if w.get_active_id()!=None and not self.loading else None);self.row(box,title,w);return w
 def entry(self,box,title,value,change,secret=False):
  w=Gtk.Entry();w.set_text(str(value or ''));w.set_visibility(not secret);w.set_width_chars(22);saved=[w.get_text()]
  def commit(*_):
   if w.get_text()!=saved[0]:saved[0]=w.get_text();change(saved[0])
   return False
  w.connect('focus-out-event',commit);w.connect('activate',commit);self.row(box,title,w);return w
 def number(self,box,title,value,lo,hi,step,change):
  group=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=5);self.pack(group,self.label(title));row=Gtk.Box(spacing=8);adjustment=Gtk.Adjustment(value=min(hi,max(lo,float(value or 0))),lower=lo,upper=hi,step_increment=step,page_increment=max(step,(hi-lo)/10));scale=Gtk.Scale(orientation=Gtk.Orientation.HORIZONTAL,adjustment=adjustment);scale.set_draw_value(False);scale.set_hexpand(True);spin=Gtk.SpinButton(adjustment=adjustment,climb_rate=step,digits=3 if step<.01 else 2 if step<1 else 0);spin.set_width_chars(6);self.pack(row,scale,True);self.pack(row,spin);self.pack(group,row);self.pack(box,group);gesture=[uuid.uuid4().hex]
  for control in (scale,spin):control.connect('scroll-event',lambda *_:True)
  def begin(*_):gesture[0]=uuid.uuid4().hex;return False
  scale.connect('button-press-event',begin);spin.connect('focus-in-event',begin);adjustment.connect('value-changed',lambda a:change(a.get_value(),gesture[0]) if not self.loading else None);return scale
 def rgba(self,text):
  c=Gdk.RGBA();text=str(text or '#ffffff')
  if len(text)==9 and text.startswith('#'):c.parse('#'+text[3:]);c.alpha=int(text[1:3],16)/255
  elif not c.parse(text):c.parse('#ffffff')
  return c
 def color(self,box,title,value,change):
  w=Gtk.ColorButton();w.set_title(self.t(title));Gtk.ColorChooser.set_use_alpha(w,True);w.set_rgba(self.rgba(value))
  def selected(*_):
   c=w.get_rgba();r,g,b,a=[round(x*255) for x in (c.red,c.green,c.blue,c.alpha)];change(('#%02x%02x%02x'%(r,g,b)) if a==255 else ('#%02x%02x%02x%02x'%(a,r,g,b)))
  w.connect('color-set',selected);self.row(box,title,w);return w
 def gradient_color(self,box,title,key,color,change,gradient,save):
  solid=Gtk.Box(orientation=Gtk.Orientation.VERTICAL);solid.set_no_show_all(True);self.pack(box,solid)
  self.color(solid,title,color,change)
  for row in solid.get_children():row.show_all()
  self.gradient(box,key,gradient,save,color,solid=solid)
 def gradient(self,box,key,current,change,start='#ffffff',palette=False,solid=None):
  import cairo
  values=dict(current or {'enabled':palette,'end':'#007aff','angle':0})
  points=[dict(p) for p in values.get('stops') or [{'offset':0,'color':start},{'offset':1,'color':values.get('end','#007aff')}]]
  selected=0;dragging=False
  panel=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8)
  track=Gtk.DrawingArea();track.set_size_request(-1,28);track.set_hexpand(True)
  tools=Gtk.Box(spacing=6);add=Gtk.Button(label='+');remove=Gtk.Button(label='−');color=Gtk.ColorButton()
  color.set_title(self.t('Elegir color'));Gtk.ColorChooser.set_use_alpha(color,True)
  add.set_tooltip_text(self.t('Añadir punto de color'));remove.set_tooltip_text(self.t('Eliminar punto de color'))
  for widget in (add,remove,color):tools.add(widget)
  def refresh():
   active=palette or values.get('enabled',False)
   if solid is not None:solid.set_visible(not active)
   track.set_sensitive(active);tools.set_sensitive(active);remove.set_sensitive(len(points)>2)
   color.set_rgba(self.rgba(points[selected]['color']));track.queue_draw()
  def update(k,v):values[k]=v;change(dict(values));refresh()
  def save():update('stops',sorted((dict(p) for p in points),key=lambda p:p['offset']))
  def x_at(t):return 10+t*max(1,track.get_allocated_width()-20)
  def offset(x):return max(0,min(1,(x-10)/max(1,track.get_allocated_width()-20)))
  def draw(_,cr):
   width=track.get_allocated_width()
   ramp=cairo.LinearGradient(10,0,max(11,width-10),0)
   for p in sorted(points,key=lambda p:p['offset']):
    c=self.rgba(p['color']);ramp.add_color_stop_rgba(p['offset'],c.red,c.green,c.blue,c.alpha)
   cr.arc(14,14,14,math.pi/2,math.pi*1.5);cr.arc(max(14,width-14),14,14,-math.pi/2,math.pi/2);cr.close_path()
   cr.set_source(ramp);cr.fill()
   for i in [n for n in range(len(points)) if n!=selected]+[selected]:
    p=points[i];c=self.rgba(p['color']);cr.arc(x_at(p['offset']),14,7,0,math.tau)
    cr.set_source_rgba(c.red,c.green,c.blue,c.alpha);cr.fill_preserve()
    cr.set_source_rgb(1,1,1);cr.set_line_width(2.5 if i==selected else 1);cr.stroke()
   return False
  def press(_,event):
   nonlocal selected,dragging
   if event.button!=1:return False
   nearest=min(range(len(points)),key=lambda i:(abs(x_at(points[i]['offset'])-event.x),i!=selected))
   if abs(x_at(points[nearest]['offset'])-event.x)<=8:selected=nearest
   else:points.append({'offset':offset(event.x),'color':points[selected]['color']});selected=len(points)-1
   dragging=True;refresh();return True
  def move(_,event):
   if dragging:points[selected]['offset']=offset(event.x);track.queue_draw()
   return dragging
  def release(_,event):
   nonlocal dragging
   if not dragging or event.button!=1:return False
   dragging=False;save();return True
  def insert(_):
   nonlocal selected
   ordered=sorted(points,key=lambda p:p['offset'])
   a,b=max(zip(ordered,ordered[1:]),key=lambda pair:pair[1]['offset']-pair[0]['offset'])
   points.append({'offset':(a['offset']+b['offset'])/2,'color':points[selected]['color']});selected=len(points)-1;save()
  def delete(_):
   nonlocal selected
   if len(points)<=2:return
   points.pop(selected);selected=min(selected,len(points)-1);save()
  def recolor(_):
   c=color.get_rgba();r,g,b,a=[round(v*255) for v in (c.red,c.green,c.blue,c.alpha)]
   points[selected]['color']='#%02x%02x%02x%02x'%(a,r,g,b);save()
  track.add_events(Gdk.EventMask.BUTTON_PRESS_MASK|Gdk.EventMask.BUTTON_RELEASE_MASK|Gdk.EventMask.POINTER_MOTION_MASK)
  for event,handler in [('draw',draw),('button-press-event',press),('motion-notify-event',move),('button-release-event',release)]:track.connect(event,handler)
  add.connect('clicked',insert);remove.connect('clicked',delete);color.connect('color-set',recolor)
  if not palette:self.toggle(panel,'Activar gradiente',values.get('enabled',False),lambda v:update('enabled',v))
  self.pack(panel,track);self.pack(panel,tools)
  if not palette:self.number(panel,'Ángulo del gradiente',values.get('angle',0),-360,360,1,lambda v,g:update('angle',v))
  if self.args.mode=='editor':
   self.pack(box,self.label('Gradiente'));self.pack(box,panel)
  else:
   exp=Gtk.Expander(label=self.t('Gradiente'));exp.add(panel);exp.set_expanded(palette);self.pack(box,exp)
  refresh()
 def chooser(self,title,save=False,patterns=None,folder=False):
  action=Gtk.FileChooserAction.SELECT_FOLDER if folder else Gtk.FileChooserAction.SAVE if save else Gtk.FileChooserAction.OPEN
  dialog=Gtk.FileChooserNative.new(self.t(title),self.window,action,self.t('Guardar' if save else 'Elegir…'),self.t('Cancelar'))
  if patterns:
   filt=Gtk.FileFilter();filt.set_name(self.t(title))
   for pattern in patterns:filt.add_pattern(pattern)
   dialog.add_filter(filt)
  if save:dialog.set_current_name('WirePulse-layout.wirepulse');dialog.set_do_overwrite_confirmation(True)
  result=dialog.run();path=dialog.get_filename() if result==Gtk.ResponseType.ACCEPT else None;dialog.destroy();return path
 def error(self,text):
  self.busy=False
  if self.finished:return
  if self.args.test_output:
   pathlib.Path(self.args.test_output).write_text(json.dumps({'valid':False,'error':text}));print(text,file=sys.stderr);self.destroy();return
  dialog=Gtk.MessageDialog(transient_for=self.window,modal=True,message_type=Gtk.MessageType.ERROR,buttons=Gtk.ButtonsType.CLOSE,text='WirePulse');dialog.set_keep_above(True);dialog.format_secondary_text(self.t(text));dialog.run();dialog.destroy()
 def build_settings(self):
  self.loading=True;self.widgets={};self.clear(self.box);self.window.set_title(self.t('Ajustes de WirePulse'));self.window.set_resizable(True)
  split=Gtk.Box(spacing=0);self.pack(self.box,split,True);sidebar=Gtk.ListBox();sidebar.set_selection_mode(Gtk.SelectionMode.SINGLE);sidebar.set_size_request(170,-1);sidebar.get_style_context().add_class('sidebar')
  for title in GROUPS:
   row=Gtk.ListBoxRow();line=Gtk.Box(spacing=10);line.set_margin_start(12);line.set_margin_end(12);line.set_margin_top(12);line.set_margin_bottom(12);icon=Gtk.Image.new_from_icon_name(ICONS[title],Gtk.IconSize.MENU);self.pack(line,icon);self.pack(line,self.label(title));row.add(line);row.group=title;sidebar.add(row)
  sidebar_column=Gtk.Box(orientation=Gtk.Orientation.VERTICAL)
  nav_scroll=Gtk.ScrolledWindow()
  nav_scroll.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC)
  nav_scroll.add(sidebar)
  self.pack(sidebar_column,nav_scroll,True)
  self.pack(sidebar_column,Gtk.Separator())
  footer=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=4)
  footer.set_border_width(8)
  for label,op,asset in [('Apoyar en Ko-fi','support-ko-fi','kofi'),('Reportar un error en GitHub','report-bug','github')]:
   button=Gtk.Button()
   button.get_accessible().set_name(self.t(label))
   button.connect('clicked',lambda _,op=op:self.command(op))
   row=Gtk.Box(spacing=8)
   icon=GdkPixbuf.Pixbuf.new_from_file_at_scale(str(ROOT/'Assets'/f'support-{asset}.png'),16,16,True)
   self.pack(row,Gtk.Image.new_from_pixbuf(icon))
   caption=self.label(label)
   caption.set_line_wrap(True)
   self.pack(row,caption,True)
   button.add(row)
   self.pack(footer,button)
  if (ROOT/'Legal').is_dir():
   legal=Gtk.Button(label=self.t('Privacidad y licencias'))
   legal.set_image(Gtk.Image.new_from_icon_name('security-high-symbolic',Gtk.IconSize.BUTTON))
   legal.set_always_show_image(True)
   legal.connect('clicked',self.show_legal)
   self.pack(footer,legal)
  self.pack(sidebar_column,footer)
  self.pack(split,sidebar_column);self.pack(split,Gtk.Separator(orientation=Gtk.Orientation.VERTICAL));right=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=0);self.pack(split,right,True)
  header=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=10);header.set_border_width(16);self.pack(right,header)
  screen_tools=Gtk.Box(spacing=8);self.pack(header,screen_tools)
  display_group=Gtk.Box(spacing=8);self.pack(screen_tools,display_group,True)
  display_label=self.label('Ajustar cada pantalla por separado');display_label.set_line_wrap(False);display_label.set_ellipsize(Pango.EllipsizeMode.END);self.pack(display_group,display_label,True)
  display_switch=Gtk.Switch();display_switch.set_valign(Gtk.Align.CENTER);display_switch.set_active(bool(self.state.get('independent',False)));display_switch.connect('notify::active',self.change_display_layout_mode);self.pack(display_group,display_switch)
  self.pack(screen_tools,self.button('Editar escritorio…',lambda:self.command('edit'), 'document-edit'))
  for importing,title in [(True,'Importar'),(False,'Exportar')]:
   button=self.button(title,lambda v=importing:self.transfer(v));button.set_tooltip_text(self.t(title+' layout…'));self.pack(screen_tools,button)
  displays=list(self.state.get('displays',{}))
  if len(displays)>1:
   if self.profile not in displays:self.profile=displays[0]
   self.choice(header,'Pantalla',displays,self.profile,self.select_profile)
  else:self.profile=''
  self.pack(right,Gtk.Separator());scroll=Gtk.ScrolledWindow();scroll.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC);self.pack(right,scroll,True);self.page=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=14);self.page.set_border_width(20);scroll.add(self.page)
  def select(_list,row):
   if row:self.group=row.group;self.build_page()
  installed=self.state.get('updates',{}).get('installed')
  if installed:
   version=self.label(f'WirePulse {installed}',dim=True)
   version.set_xalign(1)
   version.set_margin_end(12)
   version.set_margin_bottom(8)
   version.set_margin_top(5)
   self.pack(self.box,version)
  self.settings_sidebar=sidebar;sidebar.connect('row-selected',select);sidebar.select_row(sidebar.get_row_at_index(GROUPS.index(self.group)));self.loading=False;self.box.show_all()
 def select_profile(self,value):self.flush(True);self.profile=value;self.rpc('get',lambda s:self.apply(s,True))
 def target(self):return self.state.get('displays',{}).get(self.profile,self.state.get('global',{})) if self.state.get('independent') else self.state.get('global',{})
 def build_page(self):
  self.loading=True;self.widgets={};self.clear(self.page);target=self.target()
  empty={'Fondo animado','Orbe','Espectro','Reloj'} if target.get('scene') else set()
  for row in self.settings_sidebar.get_children():
   row.set_no_show_all(row.group in empty);row.set_visible(row.group not in empty)
  if self.group in empty:
   self.group='Audio';self.settings_sidebar.select_row(self.settings_sidebar.get_row_at_index(0));return
  group=self.group
  self.pack(self.page,self.label(group,24))
  if group in ('Orbe','Espectro','Tarjeta','Reloj','Fondo animado'):
   self.pack(self.page,self.button('Mover, redimensionar o añadir objetos…',lambda:self.command('edit')))
  if group=='Audio':
   area=self.section(self.page,'Audio del sistema');self.toggle(area,'Centrar la escucha en la app de música',self.state.get('focusMusicAudio',False),lambda v:self.command('property',key='FocusMusicAudio',value=v,**{'global':True}));self.widgets['capture']=self.pack(area,self.button('Detener captura' if self.state.get('audioRunning') else 'Activar audio del sistema',lambda:self.command('audio')));self.widgets['audio']=self.pack(area,self.label(self.state.get('audio','')));self.widgets['fft']=self.pack(area,self.label('',dim=True));self.widgets['tempo']=self.pack(area,self.label('',dim=True));self.pack(area,self.label('Analiza el sonido que reproducen las aplicaciones, en memoria. No usa el micrófono ni guarda grabaciones.',dim=True));meter=Gtk.DrawingArea();meter.set_size_request(-1,54);meter.connect('draw',self.draw_meters);meter.add_tick_callback(self.tick_meters);self.widgets['meters']=meter;self.pack(area,meter)
  if group=='Inicio':
   area=self.section(self.page,'Bienvenida');self.pack(area,self.button("Guía de personalización",lambda:self.command('tutorial-guide')));self.pack(area,self.button('¿Qué hay de nuevo?',lambda:self.command('show-news')));self.toggle(area,'Mostrar la splash en cada inicio',self.state.get('showSplash',False),lambda v:self.command('show-splash',value=v))
   area=self.section(self.page,'Actualizaciones');self.toggle(area,'Comprobar al iniciar',self.state.get('updates',{}).get('automatic',True),lambda v:self.command('update-automatic',value=v));self.choice(area,'Canal de actualizaciones',['stable','beta'],self.state.get('updates',{}).get('channel','stable'),lambda v:self.command('update-channel',value=v),['Estable','Beta (prereleases)']);self.pack(area,self.button('Comprobar ahora',lambda:self.command('update-check')));self.widgets['updates']=self.pack(area,self.label(self.state.get('updates',{}).get('status',''),dim=True))
   area=self.section(self.page,'Inicio de sesión');self.choice(area,'Idioma',['system','es','en'],self.state.get('languagePreference','system'),lambda v:self.command('language',value=v),['Idioma del sistema','Español','Inglés']);self.pack(area,self.label('Reinicia WirePulse para aplicar el idioma.',dim=True));self.toggle(area,'Abrir WirePulse al iniciar sesión',self.state.get('startup',False),lambda v:self.command('startup',value=v))
  if group=='Conexiones de terceros':
   self.bluetooth_controls()
   area=self.section(self.page,'Cider');self.pack(area,self.label('Cider es una aplicación de terceros. WirePulse no está afiliado a Cider ni a Apple.',dim=True));self.pack(area,self.label('En Cider, abre Connectivity, activa la API local y crea un token con permisos Playback y Lyrics. Pégalo en WirePulse → Conexiones de terceros.',dim=True));self.entry(area,'Dirección local de Cider',self.state.get('ciderUrl',''),lambda v:self.command('property',key='CiderUrl',value=v,**{'global':True}));self.entry(area,'Token de Cider',self.state.get('ciderToken',''),lambda v:self.command('property',key='CiderToken',value=v,**{'global':True}),True);self.widgets['media']=self.pack(area,self.label(self.state.get('media',''),dim=True))
   spotify=self.section(self.page,'LRCLIB');self.pack(spotify,self.label('LRCLIB funciona sin clave. Si quieres un ID opcional, crea una aplicación de cliente en lrclib.net/developers y pega su ID público aquí.',dim=True));self.entry(spotify,'ID público de LRCLIB (opcional)',self.state.get('lrclibAppId',''),lambda v:self.command('property',key='LrclibAppId',value=v,**{'global':True}))
  if group=='Fondo animado' and not target.get('scene'):
   self.choice(self.page,'Material',['Estrellas','Malla'],target.get('backgroundStyle','Estrellas'),lambda v:self.command('property',key='BackgroundStyle',value=v));self.widgets['tempo']=self.pack(self.page,self.label('Esperando un ritmo estable',dim=True))
  if group=='Reloj' and not target.get('scene'):self.font(self.page,'Fuente del reloj',target.get('clockFont','System'),lambda v:self.command('property',key='ClockFont',value=v))
  controls=self.section(self.page,group)
  for spec in self.state.get('specs',[]):
   if spec['group']==group and spec['key'] not in LAYOUT and (not target.get('scene') or group in ('Audio','Fondo','Rendimiento')):self.setting_control(controls,spec,target)
  if group=='Estadísticas técnicas':
   hero=Gtk.Box(spacing=15)
   face_box=Gtk.Fixed();face_box.set_size_request(65,64)
   face=self.label('',44);face_box.put(face,2,0)
   self.widgets['health_face']=face
   self.pack(hero,face_box)
   def start_motion(*_):
    self.animate_health_face(face)
   face.connect('map',start_motion)
   details=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=4)
   self.widgets['health_title']=self.pack(details,self.label('',21))
   self.widgets['health_reason']=self.pack(details,self.label('',dim=True))
   self.pack(hero,details,True);self.pack(self.page,hero)
   self.widgets['health_audio']=self.pack(self.page,self.label('',dim=True))
   self.pack(self.page,self.label('FPS presentados: sin medición.',dim=True))
   screens=self.section(self.page,'Pantallas')
   self.widgets['health_displays']=self.pack(screens,self.label('',dim=True))
   system=self.section(self.page,'Sistema')
   self.widgets['health_system']=self.pack(system,self.label('',dim=True))
   recommendation=self.section(self.page,'Recomendación')
   self.widgets['health_recommendation']=self.pack(recommendation,self.label('',dim=True))
   legend=Gtk.Expander(label=self.t('Estados de rendimiento'))
   legend.add(self.label('La fluidez se valora a partir del dibujo sostenido. El objetivo indica cuánto se aprovecha la frecuencia configurada.',dim=True))
   self.pack(self.page,legend)
   self.pack(self.page,self.live_log())
   self.update_health()
  if group=='Rendimiento':
   area=self.section(self.page,'Rendimiento');self.choice(area,'Perfil de rendimiento',['Automático','Calidad','Ligero'],target.get('profile','Automático'),lambda v:self.command('property',key='RenderProfile',value=v));self.toggle(area,'Pausar con una ventana maximizada',target.get('suspendMaximized',True),lambda v:self.command('property',key='SuspendMaximized',value=v));self.toggle(area,'Pausar con una app a pantalla completa',target.get('suspendFullscreen',True),lambda v:self.command('property',key='SuspendFullscreen',value=v));self.toggle(area,'Pausar animación',self.state.get('paused',False),lambda v:self.command('pause',value=v))
  full_message='Se borrarán los ajustes, los diseños de todas las pantallas y los archivos importados en WirePulse. La app se reiniciará con la configuración inicial.'
  def confirm_reset(category=None,complete=False):
   title='¿Restablecer WirePulse por completo?' if complete else 'Restablecer todos los ajustes' if category is None else 'Restablecer ajustes'
   message=full_message if complete else 'Se restablecerán todos los ajustes. Los diseños y archivos se conservan.' if category is None else 'Se restablecerán los ajustes de esta página.'
   dialog=Gtk.MessageDialog(transient_for=self.window,modal=True,message_type=Gtk.MessageType.WARNING,text=self.t(title))
   dialog.format_secondary_text(self.t(message))
   dialog.add_button(self.t('Cancelar'),Gtk.ResponseType.CANCEL)
   dialog.add_button(self.t('Restablecimiento completo' if complete else 'Restablecer'),Gtk.ResponseType.OK)
   dialog.set_default_response(Gtk.ResponseType.CANCEL)
   response=dialog.run();dialog.destroy()
   if response==Gtk.ResponseType.OK:self.command('reset-complete' if complete else 'reset-preferences',not complete,category=category)
  if group=='Zona de peligro':
   preferences=self.section(self.page,'Ajustes')
   self.pack(preferences,self.label('Se restablecerán todos los ajustes. Los diseños y archivos se conservan.',dim=True))
   self.pack(preferences,self.button('Restablecer todos los ajustes',confirm_reset))
   danger=self.section(self.page,'Elimina los datos de WirePulse')
   self.pack(danger,self.label(full_message,dim=True))
   button=self.button('Restablecimiento completo',lambda:confirm_reset(complete=True),'dialog-warning-symbolic')
   button.get_style_context().add_class('destructive-action')
   self.pack(danger,button)
  else:self.pack(self.page,self.button('Restablecer ajustes',lambda:confirm_reset(group)))
  if group=='Inicio':
   support=self.section(self.page,'Apoyo')
   credits=Gtk.Expander(label=self.t('Quiénes han apoyado en Ko-fi'))
   listing=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=5)
   def show_supporters(result):
    self.clear(listing)
    names=result.get('supporters',[])
    for name in names:
     entry=Gtk.Label(label=name,xalign=0);entry.set_line_wrap(True);self.pack(listing,entry)
    if not names:self.pack(listing,self.label('Aún no hay agradecimientos públicos.',dim=True))
    listing.show_all()
   def refresh_supporters(expander,_):
    if expander.get_expanded():self.rpc('refresh-supporters',show_supporters)
   show_supporters(self.state)
   credits.connect('notify::expanded',refresh_supporters)
   credits.add(listing);self.pack(support,credits)
  self.loading=False;self.page.show_all()
 def bluetooth_controls(self):
  receiver=self.state.get('bluetooth',{})
  area=self.section(self.page,'Recepción de audio Bluetooth')
  self.toggle(area,'Activar recepción Bluetooth',receiver.get('enabled',False),lambda enabled:self.command('bluetooth-enable',value=enabled))
  self.pack(area,self.label('Empareja el teléfono en los ajustes de Bluetooth del sistema y luego selecciónalo aquí.',dim=True))
  self.widgets['bluetooth_status']=self.pack(area,self.label('',dim=True))
  selector=Gtk.ComboBoxText()
  selector.connect('changed',lambda *_:self.update_bluetooth())
  self.pack(area,selector)
  self.widgets['bluetooth_selector']=selector
  self.bluetooth_devices=[]
  actions=Gtk.Box(spacing=8)
  self.widgets['bluetooth_connect']=self.pack(actions,self.button('Conectar Bluetooth',lambda:self.command('bluetooth-connect',value=selector.get_active_id())))
  self.widgets['bluetooth_disconnect']=self.pack(actions,self.button('Desconectar Bluetooth',lambda:self.command('bluetooth-disconnect')))
  self.pack(area,actions)
  self.update_bluetooth()
 def update_bluetooth(self):
  receiver=self.state.get('bluetooth',{})
  selector=self.widgets['bluetooth_selector']
  devices=receiver.get('devices',[])
  if devices!=self.bluetooth_devices:
   previous=selector.get_active_id() or receiver.get('connectedId')
   self.bluetooth_devices=devices
   selector.remove_all()
   for device in devices:selector.append(device['id'],device['name'])
   if previous:selector.set_active_id(previous)
  self.widgets['bluetooth_status'].set_text(receiver.get('error') or receiver.get('status',''))
  self.widgets['bluetooth_connect'].set_sensitive(receiver.get('enabled',False) and selector.get_active_id() is not None)
  self.widgets['bluetooth_disconnect'].set_sensitive(bool(receiver.get('connectedId')))
 def show_legal(self,_):
  if getattr(self,'reader_window',None):
   self.reader_window.present()
   return
  win=Gtk.Window(title=self.t('Privacidad y licencias'),transient_for=self.window,destroy_with_parent=True)
  self.reader_window=win
  win.connect('destroy',lambda *_:setattr(self,'reader_window',None))
  win.set_default_size(900,600)
  win.set_border_width(15)
  layout=Gtk.Box(spacing=18)
  win.add(layout)
  side=self.pack(layout,Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=10))
  search=self.pack(side,Gtk.SearchEntry(placeholder_text=self.t('Buscar documento')))
  nav=self.pack(side,Gtk.ScrolledWindow(),True)
  nav.set_size_request(250,-1)
  nav.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC)
  items=Gtk.ListBox()
  nav.add(items)
  folder=self.pack(side,Gtk.Button(label=self.t('Abrir archivos originales')))
  folder.connect('clicked',lambda _:self.command('open-legal'))
  detail=self.pack(layout,Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12),True)
  title=self.pack(detail,Gtk.Label(xalign=0,wrap=True,max_width_chars=55))
  scroll=self.pack(detail,Gtk.ScrolledWindow(),True)
  view=Gtk.TextView(editable=False,wrap_mode=Gtk.WrapMode.WORD_CHAR,pixels_below_lines=4)
  scroll.add(view)
  try:
   pages=[d for d in json.loads((ROOT/'Legal/reader.json').read_text(encoding='utf8')) if d['language'] in ('',self.language)]
  except (OSError,ValueError):
   pages=[]
   view.get_buffer().set_text(self.t('No se pudo leer la documentación.'))
  def select(_,row):
   if not row:return
   title.set_markup('<big><b>'+GLib.markup_escape_text(row.caption)+'</b></big>')
   view.get_buffer().set_text(row.doc['body'])
   scroll.get_vadjustment().set_value(0)
  for doc in pages:
   row=Gtk.ListBoxRow()
   row.doc=doc
   row.caption=doc[self.language]
   label=Gtk.Label(label=row.caption,xalign=0,ellipsize=Pango.EllipsizeMode.END,max_width_chars=26,margin=8)
   row.set_tooltip_text(row.caption)
   row.add(label)
   items.add(row)
  items.connect('row-selected',select)
  def update(*_):
   q=search.get_text().casefold()
   visible=[]
   for row in items.get_children():
    row.set_visible(q in row.caption.casefold())
    if row.get_visible():visible.append(row)
   if visible:items.select_row(visible[0])
   elif pages:title.set_text('');view.get_buffer().set_text('')
  search.connect('search-changed',update)
  win.show_all()
  update()
 def live_log(self):
  panel=Gtk.Expander(label=self.t('Registro en directo'))
  scroll=Gtk.ScrolledWindow()
  scroll.set_size_request(-1,210)
  view=Gtk.TextView(editable=False,monospace=True,wrap_mode=Gtk.WrapMode.WORD_CHAR)
  scroll.add(view)
  panel.add(scroll)
  path=pathlib.Path(GLib.get_user_config_dir())/'WirePulse/session.log'
  def read():
   try:
    with path.open('rb') as f:
     skip=max(0,f.seek(0,2)-16384)
     f.seek(skip)
     data=f.read(16384)
     if skip:data=data.partition(b'\n')[2]
     return data.decode('utf8','replace').rstrip()
   except OSError:return ''
  timer=None
  pending=False
  def display(future):
   nonlocal pending
   pending=False
   if timer and not future.cancelled():
    b=view.get_buffer()
    value=future.result() or self.t('Esperando registros…')
    if not b.get_has_selection() and value!=b.get_text(*b.get_bounds(),True):
     adj=scroll.get_vadjustment()
     follow=adj.get_value()+adj.get_page_size()>=adj.get_upper()-4
     b.set_text(value)
     if follow:view.scroll_to_mark(b.get_insert(),0,True,0,1)
   return False
  def refresh():
   nonlocal pending
   if not pending:
    pending=True
    self.pool.submit(read).add_done_callback(lambda future:GLib.idle_add(display,future))
   return True
  def toggle(*_):
   nonlocal timer
   if timer:GLib.source_remove(timer);timer=None
   if panel.get_mapped() and panel.get_expanded():
    timer=GLib.timeout_add_seconds(2,refresh)
    refresh()
  panel.connect('notify::expanded',toggle)
  panel.connect('map',toggle)
  panel.connect('unmap',toggle)
  return panel
 def update_health(self):
  s=self.state;displays=s.get('performance',[])
  rating=s.get('fluencyRating')
  has_drawing=any(d.get('measuresDrawing') and not d.get('paused') and not d.get('suspended') for d in displays)
  paused=bool(displays) and all(d.get('paused') or d.get('suspended') in ('pantalla completa','ventana maximizada') for d in displays)
  if paused:result=('😴','En reposo','#9bbffa','La animación está pausada.','Reanuda la animación para volver a medir.')
  elif displays and not has_drawing:result=('😌','Sin dibujo continuo','#a4a4a4','No hay visualizadores activos con medición continua.','FPS presentados: sin medición.')
  elif rating is None:result=('😌','Recopilando datos','#a4a4a4','Esperando mediciones de dibujo.','Espera a que comience el renderizado.')
  elif rating==4:result=('😁','Rendimiento excelente','#57dd75','Dibujo sostenido de alta fluidez.','No necesitas cambiar ningún ajuste.')
  elif rating==3:result=('😌','Rendimiento correcto','#79d686','Dibujo sostenido con buena fluidez.','Observa la cadencia si notas tirones.')
  elif rating==2:result=('😟','Rendimiento mejorable','#ffc466','La cadencia de dibujo puede mejorar.','Compara los FPS de actualización y dibujo.')
  elif rating==1:result=('😣','Rendimiento bajo','#ffa26e','La cadencia de dibujo es baja.','Revisa los objetos activos y el motor gráfico.')
  else:result=('😞','Rendimiento crítico','#ff8989','La cadencia de dibujo es crítica o se ha detenido.','Revisa las pantallas y los intentos sin textura libre.')
  emoji,title,color,reason,recommendation=result
  face=self.widgets['health_face']
  if face.get_text()!=emoji:
   face.set_text(emoji)
   self.animate_health_face(face)
  self.widgets['health_title'].set_markup(f'<span foreground="{color}">{GLib.markup_escape_text(self.t(title))}</span>')
  self.widgets['health_reason'].set_text(self.t(reason)+(' '+self.t('La cadencia de dibujo ha variado en las últimas muestras.') if s.get('fluencyVariable') else ''))
  self.widgets['health_audio'].set_text(self.t('Procesamiento de audio')+' · '+s.get('audio',''))
  self.widgets['health_recommendation'].set_text(self.t(recommendation))
  lines=[]
  for d in displays:
   c=d.get('objects') or {}
   lines.extend((d['name'],self.t('Refresco {0:0} Hz · Objetivo {1:0} FPS · Actualización {2:0} FPS · Dibujo {3:0} FPS').replace(':0','').format(*(round(d.get(k,0)) for k in ('refreshHz','target','scheduledFps','fps')))))
   if d.get('target',0)>0 and d.get('measuresDrawing') and not d.get('paused') and not d.get('suspended'):
    lines.append(self.t('Aprovechamiento del objetivo: {0:0}%').replace(':0','').format(round(100*d.get('fps',0)/d['target'])))
   if c:lines.append(self.t('Objetos: {0:0} visibles de {1:0} · {2:0} fotos · {3:0} GIF · {4:0} vídeos · {5:0} widgets').replace(':0','').format(*(c.get(k,0) for k in ('visible','total','stillImages','gifs','videos','widgets'))))
  self.widgets['health_displays'].set_text('\n'.join(lines))
  system=[f"{d.get('backend','')} · CPU {d.get('updateCpuMs',0):.2f}/{d.get('drawMs',0):.2f} ms" for d in displays]
  system.append(self.t('Consumo de recursos · CPU {0:0.0}% · RAM {1:0} MiB').replace(':0.0',':.1f').replace(':0','').format(s.get('cpuPercent',0),round(s.get('workingSetMiB',0))))
  now=time.monotonic()
  old=getattr(self,'resource_sample',None)
  if not old or now-old[0]>=1:
   times=os.times()
   used=times.user+times.system
   usage='…' if not old else f'{100*(used-old[1])/(now-old[0])/(os.cpu_count() or 1):.1f}%'
   try:
    resident=int(pathlib.Path('/proc/self/statm').read_text().split()[1])*os.sysconf('SC_PAGE_SIZE')/1048576
    memory=f'{resident:.1f} MiB'
   except (OSError,ValueError,IndexError):memory='—'
   self.resource_sample=(now,used,usage,memory)
  _,_,usage,memory=self.resource_sample
  user=s.get('userCpuPercent',0)
  system.extend([self.t('Desglose de recursos'),
   f"{self.t('Motor y audio')} · {self.t('CPU de usuario')} {user:.1f}% · {self.t('CPU del sistema')} {max(0,s.get('cpuPercent',0)-user):.1f}%",
   f"{self.t('Ajustes')} · CPU {usage} · RAM {memory}",
   f"{self.t('Memoria administrada')} {s.get('managedMiB',0):.1f} MiB · {self.t('Caché de GIF')} {s.get('cachedGifBytes',0)/1048576:.1f} MiB",
   f"{self.t('Texturas estimadas')} {s.get('retainedImageTextureBudgetBytes',0)/1048576:.1f} MiB",
   self.t('La memoria puede solaparse. No sumes las cifras.')])
  self.widgets['health_system'].set_text('\n'.join(system))
 def animate_health_face(self,face):
  if not face.get_mapped() or not Gtk.Settings.get_default().get_property('gtk-enable-animations'):return
  emoji=face.get_text()
  if not emoji:return
  generation=getattr(face,'motion_generation',0)+1
  face.motion_generation=generation
  def visible():
   return face.get_mapped() and face.motion_generation==generation and self.widgets.get('health_face') is face
  blink=False
  def gesture():
   nonlocal blink
   if not visible():return False
   rhythm=blink or emoji=='😌'
   blink=not blink
   anchor=face.get_parent()
   started=time.monotonic()
   def step():
    if not visible():return False
    progress=min(1,(time.monotonic()-started)/.42)
    arc=math.sin(progress*math.pi)
    dy=round((-8 if emoji=='😁' else 5 if emoji=='😞' else 0)*arc) if not rhythm else 0
    angle=(8*arc if emoji=='😴' else 9*math.sin(progress*2*math.pi) if emoji in ('😣','😟') else 0) if not rhythm else 0
    face.set_opacity(1-.24*arc if rhythm else 1)
    face.set_angle(angle)
    anchor.move(face,2,dy)
    return progress<1
   GLib.timeout_add(25,step)
   return True
  gesture()
  GLib.timeout_add_seconds(7,gesture)
 def setting_control(self,box,spec,target):
  self.covered.add(spec['key']);key=spec['key'];value=target.get('values',{}).get(key,spec.get('value',0));kind=spec['kind'];title=spec['title']
  if kind in ('bool','toggle'):self.toggle(box,title,value,lambda v:self.command('set',key=key,value=v))
  elif kind=='slider':self.number(box,title,value,spec['min'],spec['max'],spec['step'],lambda v,g:self.defer('set',key=key,value=v))
  elif kind=='color':self.gradient_color(box,title,key,value,lambda v:self.command('set',key=key,value=v),target.get('gradients',{}).get(key),lambda v:self.defer('gradient',key=key,value=v))
  else:self.entry(box,title,value,lambda v:self.command('set',key=key,value=v))
 def tick_meters(self,area,clock):
  if self.state.get('audioRunning'):area.queue_draw()
  return GLib.SOURCE_CONTINUE
 def meter_bands(self):
  if not self.state.get('audioRunning'):return ()
  path=self.state.get('meterPath')
  if path!=getattr(self,'meter_path',None):
   if getattr(self,'meter_map',None) is not None:self.meter_map.close()
   self.meter_path=path;self.meter_map=None;self.meter_stamp=0;self.meter_frame=()
   if path:
    try:
     with open(path,'rb') as file:self.meter_map=mmap.mmap(file.fileno(),272,access=mmap.ACCESS_READ)
    except (OSError,ValueError):pass
  mapped=getattr(self,'meter_map',None)
  if mapped is None:return self.state.get('bands',()) if self.state.get('age',999)<.4 else ()
  sequence,=struct.unpack_from('<I',mapped)
  if not sequence&1:
   stamp,*bands=struct.unpack_from('<q64f',mapped,8)
   if sequence==struct.unpack_from('<I',mapped)[0]:self.meter_stamp,self.meter_frame=stamp,bands
  return self.meter_frame if time.time()*1000-self.meter_stamp<400 else ()
 def draw_meters(self,area,cr):
  bands=self.meter_bands() or (0,)*64;color=area.get_style_context().get_color(Gtk.StateFlags.SELECTED);cr.set_source_rgba(color.red,color.green,color.blue,1);w=area.get_allocated_width()/64;h=area.get_allocated_height()
  for i,value in enumerate(bands):height=max(2,min(h,float(value)*h));cr.rectangle(i*w,h-height,max(1,w-2),height)
  cr.fill();return False
 def transfer(self,importing):
  path=self.chooser('Importar layout' if importing else 'Exportar layout',save=not importing,patterns=['*.wirepulse','*.zip'])
  if path:self.command('layout-import' if importing else 'layout-export',True,value=path)
 def font(self,box,title,value,change):
   w=Gtk.FontButton();w.set_use_font(False);Gtk.FontChooser.set_font_desc(w,Pango.FontDescription('Sans 12' if value=='System' else value+' 12'));w.connect('font-set',lambda *_:change(w.get_font_desc().get_family()));self.row(box,title,w)
 def build_editor(self):
  self.window.set_title(self.t('Editar escritorio'));self.window.set_type_hint(Gdk.WindowTypeHint.UTILITY);self.window.set_skip_taskbar_hint(True);self.window.set_keep_above(True);self.window.set_default_size(350,600);self.clear(self.box)
  header=Gtk.HeaderBar();header.set_title(self.t('Propiedades'));header.set_show_close_button(True);self.window.set_titlebar(header)
  scroll=Gtk.ScrolledWindow();scroll.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC);self.pack(self.box,scroll,True);panel=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12);panel.set_border_width(14);scroll.add(panel)
  self.tutorial_card=Gtk.Frame()
  lesson=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8);lesson.set_border_width(10)
  self.tutorial_title=self.label("",18);lesson.pack_start(self.tutorial_title,False,False,0)
  self.tutorial_image=Gtk.Image()
  if (ROOT/'Assets/tutorial-linux-add.png').exists():lesson.pack_start(self.tutorial_image,False,False,0)
  self.tutorial_hint=self.label("");lesson.pack_start(self.tutorial_hint,False,False,0)
  self.tutorial_properties=self.button("Ver propiedades del orbe",self.show_tutorial_properties);lesson.pack_start(self.tutorial_properties,False,False,0)
  self.tutorial_next=self.button("Siguiente",self.next_tutorial_step);lesson.pack_start(self.tutorial_next,False,False,0)
  self.tutorial_report=self.label("Si algo no va como debería, usa «Reportar un error en GitHub» en la barra lateral de Ajustes. Se agradece mucho la información que puedas aportar.",dim=True);lesson.pack_start(self.tutorial_report,False,False,0)
  lesson.pack_start(self.button("Cerrar guía",self.dismiss_tutorial),False,False,0)
  self.tutorial_card.add(lesson);self.tutorial_card.set_no_show_all(True);lesson.show_all();self.pack(panel,self.tutorial_card)
  self.tutorial_stage=None;self.tutorial_dismissed=False;self.tutorial_ready=False
  self.pack(panel,self.label('Objetos',18));self.pack(panel,self.label('Arrastra ⠿ para ordenar capas · arriba queda delante',dim=True));self.layer_model=Gtk.ListStore(str,str,bool,bool);self.layers=Gtk.TreeView(model=self.layer_model);self.layers.set_headers_visible(False);text_cell=Gtk.CellRendererText(ellipsize=Pango.EllipsizeMode.END,width_chars=16,max_width_chars=22);name_column=Gtk.TreeViewColumn('',text_cell,text=1);name_column.set_expand(True);self.layers.append_column(name_column);self.layer_buttons={}
  for key,icons in [('locked',('changes-prevent-symbolic','changes-allow-symbolic')),('visible',('view-conceal-symbolic','view-reveal-symbolic'))]:
   cell=Gtk.CellRendererPixbuf();column=Gtk.TreeViewColumn(self.t('Bloqueado' if key=='locked' else 'Visible'),cell);column.set_fixed_width(28);column.set_sizing(Gtk.TreeViewColumnSizing.FIXED);column.set_cell_data_func(cell,lambda col,renderer,model,it,data,k=key,choices=icons:renderer.set_property('icon-name',choices[bool(model[it][2 if k=='locked' else 3])]),None);self.layers.append_column(column);self.layer_buttons[column]=key
  self.layers.connect('button-press-event',self.layer_button);self.layers.set_reorderable(True);self.layers.connect('drag-begin',self.begin_layer_drag);self.layers.get_selection().connect('changed',self.select_layer);self.layer_model.connect('rows-reordered',self.reordered);self.order_actions=Gtk.Box(spacing=8);self.order_actions.pack_start(self.button('Al fondo',lambda:self.command('editor-back',True)),False,False,0);self.order_actions.pack_start(Gtk.Box(),True,True,0);self.order_actions.pack_end(self.button('Al frente',lambda:self.command('editor-front',True)),False,False,0);self.pack(panel,self.order_actions);list_scroll=Gtk.ScrolledWindow();list_scroll.set_min_content_height(135);list_scroll.set_max_content_height(200);list_scroll.set_propagate_natural_height(True);list_scroll.add(self.layers);self.pack(panel,list_scroll)
  self.properties=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12);self.pack(panel,self.properties);self.toolbar=Gtk.Window(title=self.t('Editar escritorio'));self.toolbar.set_type_hint(Gdk.WindowTypeHint.UTILITY);self.toolbar.set_skip_taskbar_hint(True);self.toolbar.set_keep_above(True);self.toolbar.set_resizable(False);self.toolbar.set_decorated(False);self.toolbar.connect('delete-event',lambda *_:(self.cancel_editor(),True)[1]);bar=Gtk.Box(orientation=Gtk.Orientation.HORIZONTAL,spacing=6);bar.set_border_width(10);self.toolbar.add(bar)
  add=Gtk.MenuButton(label=self.t('＋ Añadir'));self.tutorial_add=add;menu=Gtk.Menu()
  guided=bool(self.state.get('tutorial'))
  for kind,title in self.state.get('kinds',{}).items():
   item=Gtk.MenuItem(label=self.t(title));item.set_sensitive(not guided or kind=="orb");item.connect('activate',lambda _,k=kind:self.add_object(k));menu.append(item)
  folder=Gtk.MenuItem(label=self.t('Widget desde carpeta…'));folder.set_sensitive(not guided);folder.connect('activate',lambda *_:self.add_object('widget',True));menu.append(folder);menu.show_all();add.set_popup(menu);bar.pack_start(add,False,False,0)
  self.object_actions=[]
  for title,op in [('↶','editor-undo'),('↷','editor-redo'),('Duplicar','editor-duplicate'),('Eliminar objeto','editor-delete')]:
   action=self.button(title,lambda v=op:self.command(v,True));bar.pack_start(action,False,False,0)
   if op in ('editor-duplicate','editor-delete'):self.object_actions.append(action)
  snap=Gtk.CheckButton(label=self.t('Magnetismo'));snap.set_active(self.state.get('snap',True));snap.connect('toggled',lambda w:self.command('editor-snap',value=w.get_active()));bar.pack_start(snap,False,False,0);bar.pack_start(self.button('Propiedades',self.toggle_properties),False,False,0);bar.pack_start(self.button('Cancelar',self.cancel_editor),False,False,0);save=self.button('Guardar diseño',lambda:self.command('editor-save'));save.get_style_context().add_class('suggested-action');bar.pack_start(save,False,False,0)
  self.window.connect('size-allocate',lambda *_:self.place_inspector());self.window.connect('key-press-event',self.editor_key);self.toolbar.connect('key-press-event',self.editor_key);self.toolbar.connect('size-allocate',lambda *_:self.place_toolbar());self.toolbar.show_all();self.update_tutorial();self.update_layers();self.build_properties();self.position_editor()
 def dismiss_tutorial(self):
  self.tutorial_dismissed=True
  self.update_tutorial()
 def show_tutorial_properties(self):
  self.command("editor-tutorial-orb",True)
  self.editor_hidden=False;self.window.present()
 def next_tutorial_step(self):
  self.tutorial_ready=True
  self.update_tutorial()
 def update_tutorial(self):
  stage=0 if self.tutorial_dismissed else self.state.get('tutorial',0)
  if stage<2:self.tutorial_ready=False
  if stage==2 and self.tutorial_ready:stage=3
  if stage==self.tutorial_stage:return
  self.tutorial_stage=stage
  style=self.tutorial_add.get_style_context()
  if stage==1:style.add_class('suggested-action')
  else:style.remove_class('suggested-action')
  self.tutorial_card.set_visible(bool(stage))
  if not stage:return
  self.tutorial_title.set_text(self.t({1:"Añade tu primer orbe",2:"Personaliza el orbe",3:"Guardar diseño"}[stage]))
  self.tutorial_hint.set_text(self.t({1:"Abre «Añadir» en la barra inferior y elige «Orbe».",2:"En Propiedades, elige Original u Orbe con imagen. Prueba el color y el gradiente en Original, o elige una imagen y ajusta la opacidad. Con Canal de audio eliges si reacciona al lado izquierdo, al derecho o a ambos.",3:"Ctrl + arrastrar mueve el lienzo. Ctrl + rueda cambia el zoom. Haz doble clic en el orbe para que el marco se vuelva naranja y el zoom cambie su tamaño. Arrastra el punto para girarlo. El fondo se edita al final de Objetos. Pulsa «Guardar diseño»."}[stage]))
  self.tutorial_report.set_visible(stage==3)
  self.tutorial_properties.set_visible(stage==2);self.tutorial_next.set_visible(stage==2)
  path=ROOT/'Assets'/({1:'tutorial-linux-add.png',2:'tutorial-linux-orb.png',3:'tutorial-linux-save.png'}[stage])
  self.tutorial_image.set_visible(path.exists())
  if path.exists():self.tutorial_image.set_from_pixbuf(GdkPixbuf.Pixbuf.new_from_file_at_scale(str(path),280,84,True))
 def position_editor(self):
  s=self.state.get('screen',{});display=self.window.get_display();monitor=display.get_monitor_at_point(int(s.get('x',0)),int(s.get('y',0)));area=monitor.get_workarea()
  self.window.resize(min(350,area.width-32),max(260,min(650,area.height-110)));self.editor_area=area;self.window.move(area.x+max(8,area.width-366),area.y+12);self.toolbar.get_preferred_size();self.toolbar.resize(min(850,area.width-32),64);self.toolbar.move(area.x+max(8,(area.width-min(850,area.width-32))//2),area.y+area.height-84)
  try:
   gi.require_version('GdkX11','3.0');from gi.repository import GdkX11
   owner=GdkX11.X11Window.foreign_new_for_display(self.window.get_display(),int(self.state['owner']))
   if owner:
    self.window.realize();self.toolbar.realize();self.window.get_window().set_transient_for(owner);self.toolbar.get_window().set_transient_for(owner)
  except (ValueError,AttributeError,TypeError):pass
 def place_inspector(self):
  if not hasattr(self,'editor_area') or not self.window.get_window():return
  area=self.editor_area;w=self.window.get_window().get_width();x,y=area.x+max(8,area.width-w-12),area.y+12
  if self.window.get_position()!=(x,y):self.window.move(x,y)
 def place_toolbar(self):
  display=self.toolbar.get_display();s=self.state.get('screen',{});area=display.get_monitor_at_point(int(s.get('x',0)),int(s.get('y',0))).get_workarea();w,h=self.toolbar.get_size();self.toolbar.move(area.x+max(8,(area.width-w)//2),area.y+max(8,area.height-h-12))
 def toggle_properties(self):
  self.editor_hidden=not self.editor_hidden
  if self.editor_hidden:self.window.hide()
  else:self.window.show_all();self.fit_window();self.window.present()
 def update_layers(self):
  if not hasattr(self,'layer_model'):return
  items=self.state.get('items',[]);ids=[x['id'] for x in items];self.loading=True
  if ids!=self.item_ids or ids!=[row[0] for row in self.layer_model]:
   self.layer_model.clear()
   for item in items:self.layer_model.append([item['id'],self.layer_title(item),item.get('locked',False),item.get('visible',True)])
   self.item_ids=ids
  else:
   for row,item in zip(self.layer_model,items):row[1]=self.layer_title(item);row[2]=item.get('locked',False);row[3]=item.get('visible',True)
  for i,item in enumerate(items):
   if item['id']==self.state.get('selectedId'):self.layers.get_selection().select_path(i)
  self.loading=False
 def layer_title(self,item):return ('' if item['kind']=='background' else '⠿  ')+('○ ' if not item.get('visible',True) else '')+self.t(item.get('name',item['kind']))
 def layer_button(self,tree,event):
  if event.button!=1:return False
  hit=tree.get_path_at_pos(int(event.x),int(event.y))
  if hit and hit[1] in self.layer_buttons:
   path,column,_,_=hit;key=self.layer_buttons[column];row=self.layer_model[path];self.command('editor-property',id=row[0],key=key,value=not row[2 if key=='locked' else 3]);return True
  return False
 def select_layer(self,selection):
  if self.loading:return
  model,it=selection.get_selected()
  if it:self.command('editor-select',True,id=model[it][0])
 def begin_layer_drag(self,tree,context):
  model,row=tree.get_selection().get_selected()
  if row is not None and any(i['id']==model[row][0] and i['kind']=='background' for i in self.state['items']):Gtk.drag_cancel(context)
 def reordered(self,*_):
  if not self.loading:self.command('editor-order',ids=[row[0] for row in self.layer_model])
 def property(self,key,value,gesture=None):
  args={'id':self.state.get('selectedId'),'key':key,'value':value}
  if gesture:args['gesture']=gesture;self.defer('editor-property',**args)
  else:self.command('editor-property',**args)
 def build_properties(self):
  self.clear(self.properties);item=self.state.get('selected');self.selected=self.state.get('selectedId');self.order_actions.set_sensitive(bool(item and item.get('kind')!='background'))
  for action in self.object_actions:action.set_sensitive(self.order_actions.get_sensitive())
  if not item:self.pack(self.properties,self.label('Selecciona un objeto'));self.properties.show_all();return
  self.loading=True;kind=item['kind'];self.pack(self.properties,self.label('Propiedades generales'));self.entry(self.properties,'Nombre',item.get('name',''),lambda v:self.property('name',v));self.toggle(self.properties,'Visible',item.get('visible',True),lambda v:self.property('visible',v))
  if kind!='background':
   displays=self.state.get('transferDisplays',[])
   if displays and not item.get('locked'):
    for title,operation in [('Mover a otra pantalla','editor-move-display'),('Copiar a otra pantalla','editor-copy-display')]:
     transfer=Gtk.MenuButton(label=self.t(title))
     menu=Gtk.Menu()
     for display in displays:
      destination=Gtk.MenuItem(label=display)
      destination.connect('activate',lambda _,name=display,op=operation:self.command(op,True,id=item['id'],value=name))
      menu.append(destination)
     menu.show_all()
     transfer.set_popup(menu)
     self.pack(self.properties,transfer)
   self.toggle(self.properties,'Bloqueado',item.get('locked',False),lambda v:self.property('locked',v));self.toggle(self.properties,'Mantener proporciones',item.get('keepAspect',True),lambda v:self.property('keepAspect',v))
   grid=Gtk.Grid(column_spacing=5,row_spacing=5);angle=item.get('rotation',0)
   for row,col,title,hint,op in [(0,0,'↶ 90°','Girar a la izquierda',lambda:self.property('rotation',angle-90)),(0,1,'↑','Invertir arriba',lambda:self.command('editor-flip',key='up')),(0,2,'↷ 90°','Girar a la derecha',lambda:self.property('rotation',angle+90)),(1,0,'←','Invertir a la izquierda',lambda:self.command('editor-flip',key='left')),(1,1,'0°','Sin giro',lambda:self.property('rotation',0)),(1,2,'→','Invertir a la derecha',lambda:self.command('editor-flip',key='right')),(2,0,'Centrar','Centrar',lambda:self.command('editor-center')),(2,1,'↓','Invertir abajo',lambda:self.command('editor-flip',key='down')),(2,2,'Encajar','Encajar',lambda:self.command('editor-fit'))]:
    button=self.button(title,op);button.set_tooltip_text(self.t(hint));button.set_hexpand(True);grid.attach(button,col,row,1,1)
   self.pack(self.properties,grid)
  self.number(self.properties,'Opacidad',item.get('opacity',1),0,1,.01,lambda v,g:self.property('opacity',v,g))
  self.pack(self.properties,self.label('Apariencia y comportamiento'))
  if kind in ('image','widget'):self.pack(self.properties,self.label(pathlib.Path(item.get('asset','')).name,dim=True))
  if kind in ('text','clock','lyrics'):
   if kind=='text':
    self.pack(self.properties,self.label('Texto'));text=Gtk.TextView();text.set_wrap_mode(Gtk.WrapMode.WORD_CHAR);text.set_size_request(-1,90);buffer=text.get_buffer();buffer.set_text(item.get('text',''));gesture=uuid.uuid4().hex;buffer.connect('changed',lambda b:self.property('text',b.get_text(b.get_start_iter(),b.get_end_iter(),True),gesture));self.pack(self.properties,text)
   self.font(self.properties,'Fuente',item.get('font','System'),lambda v:self.property('font',v))
   if kind=='text':self.gradient_color(self.properties,'Color','color',item.get('color','#ffffff'),lambda v:self.property('color',v),item.get('gradients',{}).get('color'),lambda v:self.defer('editor-gradient',id=item['id'],key='color',value=v))
  if kind=='text':
   self.number(self.properties,'Tamaño de texto (0 = automático)',item.get('textSize',0),0,512,1,lambda v,g:self.property('textSize',v,g));self.toggle(self.properties,'Negrita',item.get('textBold',False),lambda v:self.property('textBold',v));self.toggle(self.properties,'Cursiva',item.get('textItalic',False),lambda v:self.property('textItalic',v));self.choice(self.properties,'Alineación',['left','center','right'],item.get('textAlign','center'),lambda v:self.property('textAlign',v),['Izquierda','Centro','Derecha']);self.choice(self.properties,'Animación de texto',['none','float','pulse','typewriter','scroll'],item.get('textAnimation','none'),lambda v:self.property('textAnimation',v),['Sin animación','Flotar','Pulso','Máquina de escribir','Desplazar']);self.number(self.properties,'Velocidad de animación',item.get('textSpeed',1),.1,5,.1,lambda v,g:self.property('textSpeed',v,g));self.number(self.properties,'Recorrido de animación',item.get('textDistance',12),0,200,1,lambda v,g:self.property('textDistance',v,g))
  def choice(label,key,ids,labels):self.choice(self.properties,label,ids,item.get(key,ids[0]),lambda v:self.command('editor-property',True,id=item['id'],key=key,value=v),labels)
  if kind=='card':self.choice(self.properties,'Leer metadatos de',['Automático','Ninguno','Apple Music','Spotify','Cider'],self.state.get('mediaSource','Automático'),lambda v:self.command('editor-media-source',True,id=item['id'],value=v))
  if kind=='background':choice('Tipo de fondo','backgroundMode',['stars','mesh','cover','custom','media','desktop'],['Estrellas','Malla','Gradiente de portada','Gradiente personalizado','Foto/Video','Fondo del sistema'])
  if kind=='background' and item.get('backgroundMode')=='media':
   path=item.get('asset','');self.pack(self.properties,self.label(pathlib.Path(path).name if path else 'Sin archivo',dim=True))
   def pick():
    file=self.chooser('Imágenes, GIF y vídeo',patterns=MEDIA)
    if file:self.command('editor-background-media',True,id=item['id'],path=file)
   self.pack(self.properties,self.button('Elegir archivo…',pick))
   if path:self.pack(self.properties,self.button('Quitar fondo',lambda:self.command('editor-background-media',True,id=item['id'],asset='')))
   self.pack(self.properties,self.label('Los vídeos se reproducen en bucle y sin audio.',dim=True))
  if kind=='background' and item.get('backgroundMode') in ('media','desktop'):
   self.number(self.properties,'Oscurecer fondo',item.get('mediaDim',0),0,100,1,lambda v,g:self.property('mediaDim',v,g))
   self.toggle(self.properties,'Pulso de brillo',item.get('mediaPulse',False),lambda v:self.property('mediaPulse',v))
   self.number(self.properties,'Intensidad del pulso',item.get('mediaPulseIntensity',45),0,100,1,lambda v,g:self.property('mediaPulseIntensity',v,g))
  if kind=='background' and item.get('backgroundMode')=='custom':self.gradient(self.properties,'color',item.get('gradients',{}).get('color'),lambda v:self.defer('editor-gradient',id=item['id'],key='color',value=v),'#361870',True)
  if kind=='background' and item.get('backgroundMode') in ('cover','custom'):self.number(self.properties,'Brillo del gradiente',item.get('coverBrightness',80),0,100,1,lambda v,g:self.property('coverBrightness',v,g))
  if kind in ('orb','spectrum'):choice('Canal de audio','audioChannel',['both','left','right'],['Ambos','Izquierdo','Derecho'])
  if kind=='spectrum':
   choice('Tipo de espectro','spectrumMode',['original','minimal'],['Original','Minimalista'])
   if item.get('spectrumMode')=='minimal':self.color(self.properties,'Color minimalista',item.get('color','#ffffff'),lambda v:self.property('color',v))
  if kind=='orb':
   choice('Tipo de orbe','orbMode',['original','image'],['Original','Orbe con imagen'])
   def texture():
    path=self.chooser('Elegir textura…',patterns=['*.png','*.jpg','*.jpeg','*.webp','*.bmp'])
    if path:self.command('editor-texture',True,id=item['id'],path=path)
   if item.get('orbMode')=='image':self.pack(self.properties,self.button('Elegir textura…',texture))
  if kind=='lyrics':
   self.toggle(self.properties,'Ocultar si no se encuentra la letra',item.get('hideMissingLyrics',False),lambda v:self.property('hideMissingLyrics',v))
   self.number(self.properties,'Tamaño de texto (0 = automático)',item.get('textSize',0),0,512,1,lambda v,g:self.property('textSize',v,g))
   self.gradient_color(self.properties,'Color del texto','color',item.get('color','#ffffff'),lambda v:self.property('color',v),item.get('gradients',{}).get('color'),lambda v:self.defer('editor-gradient',id=item['id'],key='color',value=v))
  group={'background':'Fondo animado','orb':'Orbe' ,'spectrum':'Espectro','card':'Tarjeta','clock':'Reloj','stars':'Fondo animado','mesh':'Fondo animado'}.get(kind)
  for spec in self.state.get('specs',[]):
   key=spec['key']
   if spec['group']!=group:continue
   value=item.get('style',{}).get(key,self.state.get('defaults',{}).get(key,spec.get('value',0)))
   if spec['kind'] in ('bool','toggle'):self.toggle(self.properties,spec['title'],value,lambda v,k=key:self.command('editor-style',id=item['id'],key=k,value=v))
   elif spec['kind']=='slider':self.number(self.properties,spec['title'],value,spec['min'],spec['max'],spec['step'],lambda v,g,k=key:self.defer('editor-style',id=item['id'],key=k,value=v,gesture=g))
   elif spec['kind']=='color':self.gradient_color(self.properties,spec['title'],key,value,lambda v,k=key:self.command('editor-style',id=item['id'],key=k,value=v),item.get('gradients',{}).get(key),lambda v,k=key:self.defer('editor-gradient',id=item['id'],key=k,value=v))
  self.loading=False;self.properties.show_all()
 def add_object(self,kind,folder=False):
  path=None
  if kind in ('image','widget'):
   path=self.chooser('Elegir archivo…',patterns=MEDIA if kind=='image' else ['*.html','*.htm','*.zip'],folder=folder)
   if not path:return
  args={'kind':kind}
  if path:args['path']=path
  self.command('editor-add',True,**args)
 def cancel_editor(self):
  if self.state.get('dirty') or self.pending:
   dialog=Gtk.MessageDialog(transient_for=self.window,modal=True,message_type=Gtk.MessageType.QUESTION,buttons=Gtk.ButtonsType.NONE,text=self.t('¿Descartar los cambios de este diseño?'));dialog.set_keep_above(True);dialog.add_button(self.t('Seguir editando'),Gtk.ResponseType.CANCEL);dialog.add_button(self.t('Descartar'),Gtk.ResponseType.ACCEPT);choice=dialog.run();dialog.destroy()
   if choice!=Gtk.ResponseType.ACCEPT:self.command('editor-continue');return
  self.command('editor-discard')
 def editor_key(self,window,event):
  if isinstance(window.get_focus(),(Gtk.Entry,Gtk.TextView,Gtk.SpinButton)):return False
  key=Gdk.keyval_name(event.keyval);control=bool(event.state&Gdk.ModifierType.CONTROL_MASK)
  op={'z':'editor-undo','y':'editor-redo','d':'editor-duplicate','s':'editor-save'}.get(key) if control else {'Delete':'editor-delete','BackSpace':'editor-delete'}.get(key)
  if op:self.command(op,True);return True
  if key=='Escape':self.cancel_editor();return True
  return False
 def build_experience(self):
  if self.state.get('update'):self.experience_page('update')
  elif self.state.get('setup'):self.experience_page('setup')
  elif self.state.get('layout'):self.experience_page('layout')
  elif self.state.get('news'):self.experience_page('news')
  else:self.destroy()
 def experience_page(self,phase):
  self.phase=phase
  def content():
   self.header.set_show_close_button(True);self.header.set_no_show_all(False);self.header.show_all();self.window.set_decorated(True)
   if not hasattr(self,'experience_stack'):
    self.clear(self.box)
    self.experience_stack=Gtk.Stack(transition_type=Gtk.StackTransitionType.OVER_UP,transition_duration=250)
    self.experience_stack.connect('notify::transition-running',self.prune_experience_pages)
    self.pack(self.box,self.experience_stack,True)
   scroll=Gtk.ScrolledWindow();scroll.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC);body=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=18);body.set_border_width(24);scroll.add(body);self.expanded=True
   if phase=='setup':
    self.pack(body,self.label('Vamos a preparar tu escritorio',24));choices={}
    for key,title in [('startup','Abrir WirePulse al iniciar sesión'),('automatic','Comprobar actualizaciones automáticamente'),('splash','Mostrar la splash en cada inicio'),('pauseFullscreen','Pausar con una app a pantalla completa'),('pauseMaximized','Pausar con una ventana maximizada')]:choices[key]=self.toggle(body,title,self.state.get(key,key.startswith('pause')),lambda v:None)
    if self.args.test_output:
     assert choices['pauseFullscreen'].get_active()==self.state['pauseFullscreen']
     assert choices['pauseMaximized'].get_active()==self.state['pauseMaximized']
    channel=self.choice(body,'Canal de actualizaciones',['stable','beta'],self.state.get('channel','stable'),lambda v:None,['Estable','Beta (prereleases)'])
    def save():self.rpc('save',lambda s:(setattr(self,'state',s),self.experience_page('news') if s.get('news') else self.experience_page('layout') if s.get('layout') else self.finish()),**{k:w.get_active() for k,w in choices.items()},priority=False,channel=channel.get_active_id())
    self.footer(body,save)
   elif phase=='news':
    title=self.label('Novedades de\nWirePulse',32);title.set_justify(Gtk.Justification.CENTER);title.set_xalign(.5);self.pack(body,title);version=self.label(self.state.get('version',''));version.set_xalign(.5);self.pack(body,version)
    entries=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=18)
    history=Gtk.ScrolledWindow()
    history.set_policy(Gtk.PolicyType.NEVER,Gtk.PolicyType.AUTOMATIC)
    history.set_min_content_height(240)
    history.set_max_content_height(320)
    history.set_propagate_natural_height(True)
    history.add(entries)
    self.pack(body,history,True)
    archive=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=18)
    previous=None
    for note in self.state.get('notes',[]):
     version=note.get('historyVersion')
     target=archive if version else entries
     if version and version!=previous:
      previous=version
      self.pack(target,self.label(version,13,dim=True))
     row=Gtk.Box(spacing=16);icon={'music':'audio-x-generic-symbolic','update':'view-refresh-symbolic'}.get(note.get('icon'),'starred-symbolic');image=Gtk.Image.new_from_icon_name(icon,Gtk.IconSize.DIALOG);image.set_valign(Gtk.Align.START);self.pack(row,image);copy=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=6);self.pack(copy,self.label(note['title'],18));self.pack(copy,self.label(note['description']));self.pack(row,copy,True);self.pack(target,row)
    if previous:
     toggle=Gtk.Expander(label=self.t('Cambios de versiones anteriores'))
     toggle.add(archive)
     self.pack(entries,toggle)
    self.footer(body,self.continue_news)
   elif phase=='layout':
    self.pack(body,self.label("¿Cómo empezamos?",29))
    options=Gtk.Box(spacing=16,homogeneous=True);self.pack(body,options)
    for clean in (False,True):
     name="Limpio" if clean else "Por defecto"
     button=Gtk.Button();button.get_accessible().set_name(self.t(name))
     tile=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8);tile.set_border_width(7)
     photo=ROOT/'Assets'/('onboarding-clean.png' if clean else 'onboarding-default.png')
     if photo.exists():self.pack(tile,Gtk.Image.new_from_pixbuf(GdkPixbuf.Pixbuf.new_from_file_at_scale(str(photo),225,125,True)))
     self.pack(tile,self.label(name,19))
     self.pack(tile,self.label("Tu fondo, dos espectros y espacio para añadir lo que quieras." if clean else "La plantilla de WirePulse. Puedes cambiarla más adelante.",dim=True))
     button.add(tile);button.connect('clicked',lambda _,value=clean:self.offer_tour(value));options.pack_start(button,True,True,0)
    self.footer(body,None)
   elif phase=='tour':
    title=self.label("¿Quieres aprender a usar WirePulse?",29);title.set_xalign(.5);self.pack(body,title)
    emoji=self.label('🤔',96);emoji.set_xalign(.5);self.pack(body,emoji)
    actions=Gtk.Box(spacing=10,homogeneous=True);self.pack(body,actions)
    start=self.button("Sí, hazme un tour",lambda:self.finish_layout(True));start.get_style_context().add_class('suggested-action')
    actions.pack_start(start,True,True,0);actions.pack_start(self.button("Nah, ya lo descubro yo",lambda:self.finish_layout(False)),True,True,0)
    self.footer(body,lambda:self.experience_page('layout'),"Atrás")
   else:
    self.pack(body,self.label('Hay una nueva versión de WirePulse.',24));self.pack(body,self.label(self.state.get('version','')+' → '+self.state.get('update','')));self.widgets['status']=self.pack(body,self.label(self.state.get('status','')));self.widgets['progress']=self.pack(body,Gtk.ProgressBar());actions=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=12);self.widgets['actions']=actions
    self.pack(actions,self.button('Actualizar',lambda:self.command('install')));self.pack(actions,self.button('Omitir esta versión',lambda:self.rpc('skip',lambda _:self.destroy())));self.pack(actions,self.button('No me vuelvas a preguntar',lambda:self.rpc('never',lambda _:self.destroy())));self.pack(body,actions)
   scroll.show_all()
   self.experience_stack.add(scroll);self.experience_stack.set_visible_child(scroll)
   self.box.show_all();self.fit_window();self.prune_experience_pages(self.experience_stack)
   if phase!='update':self.rpc('expanded',news=phase=='news')
  content()
 def prune_experience_pages(self,stack,*_):
  if stack.get_transition_running():return
  active=stack.get_visible_child()
  for page in stack.get_children():
   if page!=active:stack.remove(page)
 def offer_tour(self,clean):
  self.clean_layout=clean
  self.experience_page('tour')
 def finish_layout(self,tour):
  self.rpc('layout-finish',lambda _:self.finish(),clean=self.clean_layout,tour=tour)
 def continue_news(self):
  if self.state.get('layout'):
   self.rpc('ack',lambda state:(setattr(self,'state',state),self.experience_page('layout')))
  else:self.finish(True)
 def footer(self,body,action,title='Continuar'):
  news=self.phase=='news'
  key,on,off=("newsMuted","Activar canción de What's New","Silenciar canción de What's New") if news else ("muted","Activar canción de inicio","Silenciar canción de inicio")
  def label(state):return on if state.get(key) else off
  def updated(state):
   self.state=state
   mute.set_label(self.t(label(state)))
  def change():self.rpc('mute-news' if news else 'mute',updated)
  line=Gtk.Box(spacing=10);mute=self.button(label(self.state),change);self.pack(line,mute)
  if action is not None:
   finish=self.button(title,action);finish.get_style_context().add_class('suggested-action');line.pack_end(finish,False,False,0)
  self.pack(body,line)
 def finish(self,ack=False):
  if self.finishing:return
  self.finishing=True;self.box.set_sensitive(False)
  def complete(_):
   self.rpc('finish')
   def wait():
    self.rpc('get',lambda s:self.destroy() if s.get('finished') else None);return not self.finished
   GLib.timeout_add(100,wait)
  if ack:self.rpc('ack',complete)
  else:complete(None)
 def close(self,*_):
  if self.args.mode=='editor':self.editor_hidden=True;self.window.hide();return True
  if self.args.mode=='experience':
   if self.state.get('installing'):return True
   if self.expanded and self.phase!='update':self.finish(self.phase=='news');return True
  self.destroy();return True
 def destroy(self):
  if self.finished:return
  if self.args.test_output and self.args.mode=='experience' and self.finishing:
   duration=time.monotonic()-getattr(self,'smoke_close_time',time.monotonic());pathlib.Path(self.args.test_output+'-experience.json').write_text(json.dumps({'valid':duration>=.5,'closeSeconds':duration,'nativeGTK':True,'topmost':True}))
  self.finished=True;self.window.destroy()
  if getattr(self,'meter_map',None) is not None:self.meter_map.close()
  if hasattr(self,'toolbar'):self.toolbar.destroy()
  self.pool.shutdown(wait=False);Gtk.main_quit()

 def capture(self,name,done=None):
  # Wait for a native GTK layout/paint frame after changing page contents.
  def save():
   try:
    if self.args.mode=='editor':
     position=self.properties.translate_coordinates(self.window,0,0)
     assert self.properties.get_mapped() and self.properties.get_allocated_height()>100
     assert position and position[1]<self.window.get_size()[1]-50,'Object properties are outside the window'
    window=self.window.get_window();pixbuf=Gdk.pixbuf_get_from_window(window,0,0,window.get_width(),window.get_height())
    if pixbuf:pixbuf.savev(self.args.test_output+'-'+name+'.png','png',[],[])
    if done:done()
   except Exception as e:self.error('GTK visual regression: '+str(e))
   return False
  GLib.timeout_add(180,save)
 def smoke(self):
  try:
   if self.args.mode=='settings':
    for group in GROUPS:self.group=group;self.build_page()
    scene=bool(self.target().get('scene'))
    expected={s['key'] for s in self.state['specs'] if s['key'] not in LAYOUT and s['group'] in GROUPS and (not scene or s['group'] in ('Audio','Rendimiento'))};assert self.covered==expected,(self.covered,expected);assert set(GROUPS).issubset(ICONS)
    self.group='Audio';self.build_page()
    def descendants(w):
     yield w
     if isinstance(w,Gtk.Container):
      for child in w.get_children():yield from descendants(child)
    scales=[w for w in descendants(self.page) if isinstance(w,Gtk.Scale)];assert scales
    value=scales[0].get_value()
    def verify(s):
     assert abs(s['global']['values']['sensitivity']-(value+.1))<.001,s['global']['values']['sensitivity']
     self.command('edit');self.window.hide();GLib.timeout_add(300,self.smoke_wait_editor)
    def interact():scales[0].set_value(value+.1);self.flush(True);self.rpc('get',verify)
    self.capture('settings',interact);return False
   if self.args.mode=='editor':
    assert self.window.get_titlebar()!=None;self.toggle_properties();assert not self.window.get_visible();self.toggle_properties();assert self.window.get_visible()
    def step(operations,final):
     if not operations:final();return
     op,values=operations[0]
     def next(s):self.apply(s,True);step(operations[1:],final)
     self.rpc(op,next,**values)
    def after_text():
     item=self.state['selected'];assert item['kind']=='text'
     def has_scale(widget):
      return isinstance(widget,Gtk.Scale) or isinstance(widget,Gtk.Container) and any(has_scale(child) for child in widget.get_children())
     assert has_scale(self.properties),"Object properties must display a native Gtk.Scale"
     edits=[('editor-property',{'key':'text','value':'GTK · WirePulse'}),('editor-property',{'key':'rotation','value':35}),('editor-property',{'key':'opacity','value':.6}),('editor-gradient',{'key':'color','value':{'enabled':True,'end':'#00ff00','angle':45}})]
     def properties_done():
      selected=self.state['selected'];assert selected['rotation']==35 and abs(selected['opacity']-.6)<.001 and selected['text']=='GTK · WirePulse' and selected['gradients']['color']['enabled'];path=str(ROOT.parent/'tests/fixtures/disposal.gif');self.capture('editor',lambda:step([('editor-add',{'kind':'image','path':path})],after_image))
     step(edits,properties_done)
    def after_image():
     assert self.state['selected']['kind']=='image'
     reverse=list(reversed(self.state['items']))
     ordered=[i['id'] for i in reverse]
     expected=[i['id'] for i in sorted(reverse,key=lambda i:i['kind']=='background')]
     def reordered(s):
      self.apply(s,True)
      assert [i['id'] for i in s['items']]==expected,'Reordering must keep full-screen backgrounds behind the other objects'
      step([('editor-undo',{}),('editor-redo',{}),('editor-property',{'key':'locked','value':True})],after_lock)
     self.rpc('editor-order',reordered,ids=ordered)
    def after_lock():
     count=len(self.state['items']);assert self.state['selected']['locked']
     def kept(s):
      self.apply(s,True);assert len(s['items'])==count
      step([('editor-property',{'key':'locked','value':False}),('editor-snap',{'value':False}),('editor-snap',{'value':True})],save)
     self.rpc('editor-delete',kept)
    def save():
     report={'valid':True,'nativeProperties':True,'reorder':True,'undoRedo':True,'rotation':True,'gradient':True,'gif':True,'lock':True,'snap':True,'propertiesToggle':True};pathlib.Path(self.args.test_output+'-editor.json').write_text(json.dumps(report));self.command('editor-save')
    step([('editor-add',{'kind':'text'})],after_text);return False
   if not self.expanded:return True
   assert self.window.get_titlebar()!=None and self.window.get_decorated()
   assert self.window.get_window().get_state() & Gdk.WindowState.ABOVE,'Welcome is not above normal windows'
   if self.phase=='setup':
    self.capture('setup',lambda:self.experience_page('news'));return True
   def close_news():self.smoke_close_time=time.monotonic();self.window.close();self.window.close()
   self.capture('news',close_news);return False
  except Exception as e:self.error('GTK regression: '+str(e));return False
 def smoke_wait_editor(self):
  try:
   path=pathlib.Path(self.args.test_output+'-editor.json')
   if not path.exists():return True
   self.smoke_editor=json.loads(path.read_text());assert self.smoke_editor['valid'];self.command('gtk-test-welcome');GLib.timeout_add(300,self.smoke_wait_welcome);return False
  except Exception as e:self.error(str(e));return False
 def smoke_wait_welcome(self):
  try:
   path=pathlib.Path(self.args.test_output+'-experience.json')
   if not path.exists():return True
   experience=json.loads(path.read_text());assert experience['valid'];self.test_finishing=True;self.rpc('gtk-test-finish',lambda _:self.destroy(),value={'valid':True,'gtk':Gtk.get_major_version(),'controls':sorted(self.covered),'editor':self.smoke_editor,'welcome':experience});return False
  except Exception as e:self.error(str(e));return False

def recovery(payload):
 import base64
 data=json.loads(base64.b64decode(payload))
 Gtk.init(None)
 dialog=Gtk.Dialog(title='WirePulse')
 dialog.set_default_size(565, 380)
 dialog.set_position(Gtk.WindowPosition.CENTER)
 box=dialog.get_content_area()
 box.set_border_width(20)
 box.set_spacing(12)
 def label(text):
  item=Gtk.Label(label=text, xalign=0)
  item.set_line_wrap(True)
  item.set_max_width_chars(58)
  return item
 header=Gtk.Box(spacing=16)
 face=label('😟')
 face.override_font(Pango.FontDescription('48'))
 header.pack_start(face,False,False,0)
 title=label(data['title'])
 title.override_font(Pango.FontDescription('Bold 18'))
 header.pack_start(title,True,True,0)
 box.pack_start(header,False,False,0)
 for key in ('description','summary'):
  box.pack_start(label(data[key]),False,False,0)
 details=Gtk.Expander(label=data['details'])
 details_content=Gtk.Box(orientation=Gtk.Orientation.VERTICAL,spacing=8)
 details_content.pack_start(label(data['record']),False,False,0)
 copy=Gtk.Button(label=data.get('copy','Copy technical details'))
 copy.connect('clicked',lambda *_:Gtk.Clipboard.get(Gdk.SELECTION_CLIPBOARD).set_text(data['summary']+'\n'+data['record'],-1))
 details_content.pack_start(copy,False,False,0)
 if data.get('log') and pathlib.Path(data['log']).is_file():
  open_log=Gtk.Button(label=data['openLog'])
  open_log.connect('clicked',lambda *_:Gio.AppInfo.launch_default_for_uri(pathlib.Path(data['log']).as_uri(),None))
  details_content.pack_start(open_log,False,False,0)
 details.add(details_content)
 box.pack_start(details,False,False,0)
 box.pack_start(label(data['privacy']),False,False,0)
 report=Gtk.Button(label=data['report'])
 logo=ROOT/'Assets'/'support-github.png'
 if logo.exists():
  report.set_image(Gtk.Image.new_from_pixbuf(GdkPixbuf.Pixbuf.new_from_file_at_scale(str(logo),16,16,True)))
  report.set_always_show_image(True)
 def open_report(_):
  def completed(_source,result):
   try:
    Gio.AppInfo.launch_default_for_uri_finish(result)
   except GLib.Error as error:
    message=Gtk.MessageDialog(transient_for=dialog,modal=True,message_type=Gtk.MessageType.ERROR,
                              buttons=Gtk.ButtonsType.CLOSE,text=str(error))
    message.run()
    message.destroy()
  Gio.AppInfo.launch_default_for_uri_async(data['url'],None,None,completed)
 report.connect('clicked',open_report)
 box.pack_start(report,False,False,0)
 for key,result in (('close',12),('safe',11),('restart',10)):
  dialog.add_button(data[key],result)
 dialog.set_default_response(10)
 dialog.show_all()
 choice=dialog.run()
 dialog.destroy()
 return choice if choice in (10,11,12) else 12

def main():
 if len(sys.argv)==3 and sys.argv[1]=='--recovery':
  sys.exit(recovery(sys.argv[2]))
 parser=argparse.ArgumentParser();parser.add_argument('--socket',required=True);parser.add_argument('--mode',choices=['settings','editor','experience'],required=True);parser.add_argument('--test-output');args=parser.parse_args();Gtk.init(None);app=Companion(args);Gtk.main()
if __name__=='__main__':main()
