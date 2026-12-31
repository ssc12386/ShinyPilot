// SPDX-License-Identifier: GPL-3.0-or-later
#pragma once
#include <atomic>
#include <functional>
#include <array>
#include <mutex>
#include <string>
#include <QFile>
#include <QMenu>
#include <QRegularExpression>
#include <cmath>
#include <QThread>
#include <QAction>
#include <QApplication>
#include <QMenuBar>
#include <QMainWindow>
#include <QPointer>
#include <QPushButton>
#include <QStatusBar>
#include <QToolBar>
#include <QShortcut>
#include <QHBoxLayout>
namespace Pilot7 {
inline std::atomic_bool locked{false},confirmed{false};
inline std::atomic_uint pad{0};
inline std::atomic_uint ack{0};
inline std::mutex info_mutex;
inline std::string active_gpu;
inline int boot_error_code{0};
inline std::string boot_error_msg;
inline QString Endpoint() {
    auto s=qEnvironmentVariable("SHINYPILOT7_PIPE");
    if (s.size()!=32 || s.contains(QRegularExpression(QStringLiteral("[^0-9a-f]")))) return {};
    return s;
}
inline void SetActiveGpu(const QString& name) {
    std::scoped_lock lock{info_mutex};
    active_gpu = name.toUtf8().toStdString();
}
inline std::string GetActiveGpu() {
    std::scoped_lock lock{info_mutex};
    return active_gpu;
}
inline void SetBootError(int code, const QString& msg) {
    std::scoped_lock lock{info_mutex};
    boot_error_code = code;
    boot_error_msg = msg.toUtf8().toStdString();
}
inline void ReportFatal(int code, const QString& msg) {
    const auto root = qEnvironmentVariable("SHINYPILOT7_USER");
    if (!root.isEmpty()) {
        QFile f(root + QStringLiteral("pilot.error"));
        if (f.open(QIODevice::WriteOnly | QIODevice::Truncate)) {
            QByteArray text = QString::number(code).toUtf8() + "\n" + msg.toUtf8();
            f.write(text);
            f.flush();
        }
    }
    std::_Exit(code);
}
class Guard final : public QObject {
    QMainWindow* win;
    QWidget* controls;
    QList<QPointer<QAction>> saved;
    QList<QPointer<QShortcut>> hotkeys;
    bool status=true;
    std::function<void(bool)> setSpeed;
public:
    explicit Guard(QMainWindow* w,std::function<void(bool)> speed={}): QObject(w),win(w),setSpeed(std::move(speed)) {
        controls=new QWidget(w);
        auto* layout=new QHBoxLayout(controls);
        layout->setContentsMargins(0,0,0,0);layout->setSpacing(3);layout->addStretch();
        constexpr std::array<int,12> keys{9,6,7,4,5,8,0,1,10,11,2,3};
        const char* names[]={"X","←","→","↑","↓","A","B","Y","L","R","Select","Start"};
        for (int i=0;i<12;++i) {
            auto* b=new QPushButton(QString::fromUtf8(names[i]),controls);
            b->setFocusPolicy(Qt::NoFocus);
            b->setFixedWidth(i>=10?46:26);
            unsigned bit=1u<<keys[i];
            connect(b,&QPushButton::pressed,this,[bit]{if(!locked) pad.fetch_or(bit);});
            connect(b,&QPushButton::released,this,[bit]{pad.fetch_and(~bit);});
            layout->addWidget(b);
        }
        layout->addStretch();controls->setSizePolicy(QSizePolicy::Expanding,QSizePolicy::Preferred);
        auto* bar=new QToolBar(tr("Virtual controls"),w);
        bar->setObjectName(QStringLiteral("PilotControls"));
        bar->setMovable(false);
        bar->setFloatable(false);
        bar->addWidget(controls);
        bar->setStyleSheet(QStringLiteral("QToolBar {background:#13161D; border:none; padding:2px;} QPushButton{color:#E6EBF5; background:#242A36; border:1px solid #394054; border-radius:4px; min-height:25px;} QPushButton:pressed{color:#13161D; background:#F2CA66;} QPushButton:disabled{color:#738299;}"));
        w->addToolBar(Qt::BottomToolBarArea,bar);
        qApp->installEventFilter(this);
    }
    void Finish() {
        Apply(false);
        confirmed=true;
        win->close();
        confirmed=false;
    }
    void Apply(bool on) {
        controls->setEnabled(!on);pad=0;
        if (on && !locked.exchange(true)) {
            for (auto* a:win->findChildren<QAction*>()) {
                const auto name=a->objectName();
                if (!a->isEnabled() || a->isSeparator() || name==QStringLiteral("action_About") ||
                    name==QStringLiteral("action_FAQ") || (a->menu() && a->menu()->parent()==win->menuBar())) continue;
                saved.push_back(a);
                a->setEnabled(false);
            }
            for(auto* k:win->findChildren<QShortcut*>()) if(k->isEnabled()){
                hotkeys.push_back(k);k->setEnabled(false);
            }
            if(setSpeed)setSpeed(true);
            status=win->statusBar()->isEnabled();
            win->statusBar()->setEnabled(false);
        } else if(!on && locked.exchange(false)) {
            for(auto& a:saved) if(a) a->setEnabled(true);
            for(auto& k:hotkeys) if(k) k->setEnabled(true);
            if(setSpeed)setSpeed(false);
            saved.clear();hotkeys.clear();
            win->statusBar()->setEnabled(status);
        }
    }
    bool eventFilter(QObject* o,QEvent* e) override {
        auto t=e->type();
        if(t==QEvent::ApplicationDeactivate || t==QEvent::WindowDeactivate) pad=0;
        if(!locked) return false;
        if(t==QEvent::Shortcut || t==QEvent::Drop || t==QEvent::DragEnter ||
           t==QEvent::FileOpen || t==QEvent::KeyPress || t==QEvent::KeyRelease ||
           (o==win && t==QEvent::Close)) {e->ignore();return true;}
        return false;
    }
};
inline QPointer<Guard> guard;
inline void Install(QMainWindow* w,std::function<void(bool)> speed={}) {
    if(!Endpoint().isEmpty() && !guard) guard=new Guard(w,std::move(speed));
}
inline void Finish() {
    QMetaObject::invokeMethod(qApp,[]{if(guard)guard->Finish();},Qt::QueuedConnection);
}
inline void SetMode(bool on,unsigned seq) {
    QMetaObject::invokeMethod(qApp,[on,seq]{
        if(guard) {guard->Apply(on);ack=seq;}
    }, Qt::QueuedConnection);
}
}
