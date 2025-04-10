'use strict'
const gulp = require('gulp');
const sass = require('gulp-sass')(require('sass'));
const { dest } = require('vinyl-fs');
const ts = require('gulp-typescript');
const tsProject = ts.createProject('tsconfig.json');

const transpileSassToCss = (cb) => {
    return gulp.src('src/scss/style.scss')
    .pipe(sass())
    .pipe(dest('src/css'));
};

const watchSassFile = () => {
    //   If you want to run the transpileSassToCss function when
    // multiple files are changed, put the file paths in the array
    return gulp.watch(['src/scss/**/*.scss'], transpileSassToCss);
    //   This glob tells gulp to watch all the files suffixed with .scss
    //   in the sass folder & in folders in the sass folder
};

const transpileTsToJs = (cb) => {
    return gulp.src('src/ts/site.ts')
    .pipe(tsProject()).js
    .pipe(gulp.dest('dist/js'));
}

const watchTypeScriptFile = (cb) => {
    return gulp.watch(['src/ts/**/*.ts'], transpileTsToJs)
}

const beingWatched = (cb) => {
    console.log('I am being watched');
    cb();
};



exports.default = gulp.parallel(beingWatched, watchSassFile, watchTypeScriptFile);